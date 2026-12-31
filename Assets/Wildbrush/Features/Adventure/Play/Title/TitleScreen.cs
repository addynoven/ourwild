using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Explore;
using Wildbrush.Scenery;
using Wildbrush.Studio;
using Plant = Wildbrush.Core.Plant;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The first thing one sees: the cabin at dusk, the camera drifting over the water, and four words. Behind
    /// it runs a throwaway copy of the last adventure (else map 77), which is never written over the kept one.
    /// It is gone, with all it made, as soon as one of the words has done its work.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class TitleScreen : MonoBehaviour
    {
        private const float Dark = .6f, Away = 19f, Field = 60f;
        /// <summary>Seconds the camera takes into the eyes, and how far above and behind them it starts.</summary>
        private const float Sink = 1.8f, Above = 1.1f, Behindhand = .7f;
        private const int Map = 77;

        /// <summary>The screen's page: it stands until a word closes it, and nothing dims the picture behind it.</summary>
        private sealed class Page : IStudioPage, IStandingPage, ITouchTyping
        {
            private readonly TitleScreen title;
            public Page(TitleScreen title) => this.title = title;
            public bool Typing => title.friend != null ? title.friend.Typing : title.choice != null && title.choice.Typing;
            string ITouchTyping.Field => title.friend?.Field;
            string ITouchTyping.FieldValue => title.friend?.FieldValue ?? "";
            float ITouchTyping.FieldLine => title.friend?.FieldLine ?? 0f;
            void ITouchTyping.Typed(string words) => title.friend?.Typed(words);
            public void Open(StudioScreen studio) { }
            public void Close() { }
            public bool Tick(Keyboard keys, Mouse mouse)
            {
                title.PageTick(keys, mouse);
                return true;
            }
            public void Draw() => title.PageDraw();
        }

        private StudioScreen studio;
        private AdventureState kept;
        private LandMaking behind, ahead;
        private NewChoice choice;
        /// <summary>The sheet "Join a friend", while it is open.</summary>
        private TogetherPage friend;
        private bool steppedAside;
        private List<TitleWord> words;
        private Action leaveFor;
        private Texture2D fall;
        private Vector3 cabin, stand, aside, forward;
        private float yaw, since, veil = 1f, veilTo = 1f, choosing, sinking = -1f;
        /// <summary>The walker whose eyes the camera is sinking into; and that a word led to one.</summary>
        private Explorer into;
        private bool toWalker;
        private float[] warm;
        private int at;
        private bool live;
        private string said = "";

        /// <summary>The title is up, or on its way out.</summary>
        public static bool Up { get; private set; }

        public static TitleScreen Open(StudioScreen studio)
        {
            var title = new GameObject("Title").AddComponent<TitleScreen>();
            title.studio = studio;
            Up = true;
            title.Begin();
            return title;
        }

        /// <summary>A word at the foot of the start page: why one is back here.</summary>
        public void Say(string words)
        {
            if (!string.IsNullOrEmpty(words)) said = words;
        }

        /// <summary>The friend's valley has come: the title and all it made go before it is begun.</summary>
        private void StepAside()
        {
            steppedAside = true;
            Up = false;
            behind?.Stop();
            behind = null;
            friend = null;
            End();
            Destroy(gameObject);
        }

        private readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        private int frames;

        /// <summary>How long the way to a title that answers took, piece by piece, for the log.</summary>
        private void Mark(string what) => Debug.Log($"TITLE: {what} at {clock.Elapsed.TotalSeconds:F1} s, frame {frames}");

        private void Begin()
        {
            string file = StartPage.Kept;
            if (File.Exists(file))
            {
                try
                {
                    WorldData world = WorldStore.Load(file);
                    if (world != null && world.Blocks.TryGetValue(AdventureState.Block, out byte[] block))
                    {
                        kept = AdventureState.Read(block);
                        Behind(world);
                    }
                }
                catch (Exception e) when (!(e is OutOfMemoryException))
                {
                    Debug.LogWarning("Could not read the adventure: " + e.Message);
                    said = "The last adventure cannot be read.";
                    kept = null;
                }
            }
            if (!live) behind = new LandMaking(Map, "");
            words = TitleRules.Words(kept != null, Together.Possible);
#if UNITY_WEBGL && !UNITY_EDITOR
            words.Remove(TitleWord.Leave); // a tab is left by closing it
#endif
            warm = new float[words.Count];
            studio.Show(() => new Page(this));
        }

        /// <summary>Set the kept adventure's land living behind the title, out of a copy of its file.</summary>
        private void Behind(WorldData world)
        {
            string copy = Path.Combine(Application.temporaryCachePath, "title.wild");
            // The cabin's own notes are left out: its stove burns and its lamps are lit.
            world.Blocks.Remove("part.cabin");
            world.Left = null;
            Directory.CreateDirectory(Path.GetDirectoryName(copy));
            WorldStore.Save(world, copy);
            AdventurePlay.Continue(studio, StartPage.KitOf(studio), copy);
            Settle();
        }

        /// <summary>The adventure behind has begun: nothing of it is saved, and the camera takes its place.</summary>
        private void Settle()
        {
            studio.Frozen = true;
            live = true;
            // Nothing in the hands: an axe or a lantern would hang before the camera.
            if (AdventurePlay.Current != null) AdventurePlay.Current.Me.Held = null;
            WorldData world = studio.World;
            world.Hour = TitleRules.Hour(since);
            Spots.First(world, PlaceType.Cabin, out MapPlace home);
            cabin = new Vector3(home.X, world.Height(home.X, home.Z), home.Z);
            // In front of the deck, over the water, a little to one side; else wherever no trunk is in the way.
            float best = 28f;
            foreach (float turn in new[] { 28f, 10f, 45f, -15f, -35f, 65f })
                if (Clear(world, home, turn))
                {
                    best = turn;
                    break;
                }
            float a = (home.Yaw + best) * Mathf.Deg2Rad;
            float x = home.X + Mathf.Sin(a) * Away, z = home.Z + Mathf.Cos(a) * Away;
            stand = new Vector3(x, Mathf.Max(world.Height(x, z), WorldData.WaterLevel) + Explorer.EyeHeight, z);
            yaw = Mathf.Atan2(home.X - x, home.Z - z) * Mathf.Rad2Deg;
            forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            aside = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            // The words stand on the left: the cabin a little right of the middle.
            yaw -= 9f;
            Aim();
            studio.View.Finish(studio.Walker.Position, studio.View3, true);
            studio.View.Light(studio.Walker.Position);
            veilTo = 0f;
        }

        private static bool Clear(WorldData world, in MapPlace home, float turn)
        {
            float a = (home.Yaw + turn) * Mathf.Deg2Rad, sin = Mathf.Sin(a), cos = Mathf.Cos(a);
            var trees = new List<Plant>();
            Scatter.Trees(world, home.X - Away - 2f, home.Z - Away - 2f, (Away + 2f) * 2f, trees);
            foreach (Plant tree in trees)
            {
                float dx = tree.X - home.X, dz = tree.Z - home.Z, along = dx * sin + dz * cos, off = Mathf.Abs(dx * cos - dz * sin);
                if (along > 5f && along < Away + 2f && off < 2.5f) return false;
            }
            return true;
        }

        private void Aim()
        {
            float drift = TitleRules.Glide(since);
            Vector3 eye = stand + aside * drift + forward * (drift * .25f);
            // Setting out, the camera begins to sink while the dark comes.
            if (toWalker) eye += forward * (veil * .8f) - Vector3.up * (veil * .4f);
            studio.Walker.Put(eye - Vector3.up * Explorer.EyeHeight, yaw - drift * .6f, -2f, true);
        }

        /// <summary>Once a frame under the title's page, before the adventure behind is drawn.</summary>
        private void PageTick(Keyboard keys, Mouse mouse)
        {
            if (!live)
            {
                // Nobody sees this one being made: no waiting for its line of ink.
                if (behind == null) return;
                if (frames++ == 0) Mark("first look");
                behind.Step(Time.unscaledDeltaTime);
                if (behind.Made)
                {
                    behind.Stop();
                    Mark("valley made");
                    WorldData world = behind.World;
                    behind = null;
                    // Beginning closes this page: it is opened again at once.
                    AdventurePlay.New(studio, StartPage.KitOf(studio), world, "77", 1, Path.Combine(Application.temporaryCachePath, "title.wild"));
                    Mark("valley begun");
                    Settle();
                    Mark("valley shown");
                    studio.Show(() => new Page(this));
                }
                return;
            }
            since += Mathf.Min(Time.unscaledDeltaTime, .05f);
            studio.World.Hour = TitleRules.Hour(since);
            Atmosphere.Day(studio.World.Hour);
            Atmosphere.Fog(0f, 90f);
            studio.View3.fieldOfView = Field;
            Aim();
            if (leaveFor != null) return;
            if (friend != null)
            {
                if (keys != null && keys.escapeKey.wasPressedThisFrame)
                {
                    friend.Back();
                    friend = null;
                }
                else if (!friend.Tick(keys, mouse)) friend = null;
                return;
            }
            if (ahead != null)
            {
                if (ahead.Step(Time.unscaledDeltaTime)) SetOut();
                return;
            }
            Vector2 point = default;
            bool clicked = false, moved = false;
            if (mouse != null)
            {
                Vector2 p = mouse.position.ReadValue();
                point = new Vector2(p.x, Screen.height - p.y);
                clicked = mouse.leftButton.wasPressedThisFrame;
                moved = mouse.delta.ReadValue() != Vector2.zero;
            }
            for (int i = 0; i < words.Count; i++)
            {
                if ((moved || clicked) && WordAt(i).Contains(point))
                {
                    at = i;
                    if (clicked) Take(words[i]);
                }
                warm[i] = Mathf.MoveTowards(warm[i], i == at ? 1f : 0f, Time.unscaledDeltaTime * 6f);
            }
            if (choice != null && clicked && choice.Click(Choice(), point)) Ask();
            if (keys == null || leaveFor != null) return;
            bool enter = keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame;
            if (choice != null && choice.Typing)
            {
                if (enter) Ask();
                if (keys.escapeKey.wasPressedThisFrame) choice.Typing = false;
                return;
            }
            if (keys.escapeKey.wasPressedThisFrame) choice = null;
            if (keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame) at = (at + 1) % words.Count;
            if (keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame) at = (at + words.Count - 1) % words.Count;
            if (!enter) return;
            // With the sheet open, Enter on its own word sets out.
            if (choice != null && words[at] == TitleWord.NewAdventure) Ask();
            else Take(words[at]);
        }

        private void Take(TitleWord word)
        {
            switch (word)
            {
                case TitleWord.GoOn:
                    choice = null;
                    Leave(() => AdventurePlay.Continue(studio, StartPage.KitOf(studio), StartPage.Kept));
                    break;
                case TitleWord.NewAdventure:
                    if (choice != null) return;
                    choice = new NewChoice();
                    choosing = 0f;
                    break;
                case TitleWord.JoinFriend:
                    choice = null;
                    said = "";
                    friend = new TogetherPage(studio, StartPage.KitOf(studio), false);
                    Together.Arriving = StepAside;
                    break;
                case TitleWord.BuildWorld:
                    choice = null;
                    Leave(null);
                    break;
                case TitleWord.Leave:
                    Application.Quit();
                    break;
            }
        }

        /// <summary>For pictures by script: the adventure they keep is this file, not the player's.</summary>
        public static void KeepIn(string path) => StartPage.KeptElsewhere = path;

        /// <summary>For pictures by script: what a player's keys would do.</summary>
        public void PictureNew() => Take(TitleWord.NewAdventure);

        /// <summary>For tests by script: words are up and take clicks; and where the pointer must go for two of them.</summary>
        public bool PictureReady => live && veil <= 0f;
        public Vector2 PictureNewAt => Pointer(WordAt(words.IndexOf(TitleWord.NewAdventure)));
        public Vector2 PictureSetOutAt => Pointer(NewChoice.SetOut(Choice()));
        private static Vector2 Pointer(Rect at) => new Vector2(at.center.x, Screen.height - at.center.y);

        public void PictureSetOut()
        {
            Take(TitleWord.NewAdventure);
            // An adventure that is kept asks twice.
            Ask();
            if (ahead == null) Ask();
        }

        private void Ask()
        {
            // Also a kept file that cannot be read is only written over when asked twice.
            if (choice.Ready(File.Exists(StartPage.Kept), out int number, out string code)) ahead = new LandMaking(number, code);
        }

        private void SetOut()
        {
            LandMaking land = ahead;
            Season season = choice.Season;
            land.Stop();
            Leave(() => StartPage.Begin(studio, land, season));
        }

        /// <summary>Into the dark, and there the land behind is exchanged for what comes (null: the studio).</summary>
        private void Leave(Action then)
        {
            leaveFor = then ?? (() => { });
            toWalker = then != null;
            veilTo = 1f;
        }

        private void Exchange()
        {
            Action then = leaveFor;
            leaveFor = null;
            End();
            try
            {
                then();
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Could not set out: " + e.Message);
                studio.Tell("That adventure cannot be read", 4f);
            }
            ahead = null;
            choice = null;
            into = toWalker ? studio.Walker : null;
            sinking = 0f;
            veilTo = 0f;
        }

        /// <summary>The adventure behind goes, with nothing written, and the studio's own world is back.</summary>
        private void End()
        {
            if (!live) return;
            live = false;
            // Quiet, so that the book takes no picture of the title for the kept adventure.
            bool quiet = studio.Quiet;
            studio.Quiet = true;
            studio.EndAdventure();
            studio.Quiet = quiet;
            studio.Frozen = false;
            try
            {
                File.Delete(Path.Combine(Application.temporaryCachePath, "title.wild"));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Could not clear the title's copy: " + e.Message);
            }
        }

        private void Update()
        {
            veil = Mathf.MoveTowards(veil, veilTo, Mathf.Min(Time.unscaledDeltaTime, .05f) / Dark);
            if (leaveFor != null && veil >= 1f) Exchange();
            else if (sinking >= 0f)
            {
                sinking = Mathf.Min(1f, sinking + Mathf.Min(Time.unscaledDeltaTime, .05f) / Sink);
                if (veil <= 0f && (sinking >= 1f || into == null)) Destroy(gameObject);
            }
        }

        /// <summary>The first moments on foot: the camera comes down from above and behind into the walker's eyes.
        /// After the studio has set the camera, so the walker itself is not touched.</summary>
        private void LateUpdate()
        {
            if (sinking < 0f || into == null || studio.Walker != into || into.Indoors) return;
            // What is held was already set at the eyes, and would be seen to float there.
            if (!string.IsNullOrEmpty(AdventurePlay.Current?.Me.Held)) return;
            float left = 1f - Mathf.SmoothStep(0f, 1f, sinking);
            Vector3 back = Quaternion.Euler(0f, into.Yaw, 0f) * Vector3.back;
            studio.View3.transform.SetPositionAndRotation(into.Eye + (Vector3.up * Above + back * Behindhand) * left,
                Quaternion.Euler(into.Pitch + 9f * left, into.Yaw, 0f));
        }

        private void OnDestroy()
        {
            // Stepped aside, another title may stand already.
            if (!steppedAside)
            {
                Up = false;
                Together.Arriving = null;
            }
            behind?.Stop();
            ahead?.Stop();
            if (fall != null) Destroy(fall);
        }

        private static float Unit => Mathf.Max(.7f, Mathf.Min(Screen.height / 1080f, Screen.width / 1770f));

        private Rect WordAt(int i)
        {
            // Under a finger the words stand further apart, and begin higher so that all of them fit.
            bool finger = StudioScreen.Touching;
            float u = Unit, pitch = finger ? Mathf.Max(66f * u, TouchMath.Finger + 2f) : 66f * u;
            float y = Screen.height * (finger ? words.Count > 4 ? .34f : .37f : .46f) + i * pitch;
            // "Go on" has its small line under it.
            if (words[0] == TitleWord.GoOn && i > 0) y += 26f * u;
            return new Rect(Screen.width * .075f, y, 380f * u, finger ? pitch - 2f : 54f * u);
        }

        private static Rect Sheet()
        {
            float u = Paper.Unit, wide = (NewChoice.Wide + 40f) * u, high = (NewChoice.High + 60f) * u;
            return new Rect(Screen.width - wide - 60f * u, (Screen.height - high) * .5f, wide, high);
        }

        private static Rect Choice()
        {
            Rect sheet = Sheet();
            float u = Paper.Unit;
            return new Rect(sheet.x + 20f * u, sheet.y + 20f * u, NewChoice.Wide * u, NewChoice.High * u);
        }

        private void PageDraw()
        {
            if (leaveFor != null && veil >= 1f) return;
            float u = Unit;
            Ui.Alpha = 1f;
            // A soft dark that fades to nothing, so that the words read on bright mist too.
            Ui.Picture(new Rect(0f, 0f, Screen.width * .55f, Screen.height), Fall(), Color.white);
            float x = Screen.width * .075f;
            Ui.Name(new Rect(x, Screen.height * .24f, 600f * u, 120f * u), "Wildbrush", 96f * u, Ui.Cream, TextAnchor.MiddleLeft);
            for (int i = 0; i < words.Count; i++)
            {
                Rect box = WordAt(i);
                box.x += warm[i] * 8f * u;
                Ui.Name(box, TitleRules.Text(words[i]), 33f * u, Color.Lerp(Ui.Cream, Ui.Gold, warm[i]), TextAnchor.MiddleLeft);
                if (words[i] == TitleWord.GoOn)
                    Ui.Label(new Rect(box.x, box.yMax - 4f * u, box.width, 26f * u), TitleRules.Kept(kept.Day, kept.Played), 19f * u,
                        Ui.Cream, TextAnchor.MiddleLeft);
            }
            if (said.Length > 0) Ui.Label(new Rect(x, Screen.height * .86f, 500f * u, 30f * u), said, 20f * u, Ui.Cream, TextAnchor.MiddleLeft);
            if (friend != null)
            {
                friend.Draw();
                return;
            }
            if (choice == null) return;
            // The sheet turns up softly from below.
            choosing = Mathf.MoveTowards(choosing, 1f, Event.current.type == EventType.Repaint ? Time.unscaledDeltaTime * 3.5f : 0f);
            float come = 1f - (1f - choosing) * (1f - choosing);
            Ui.Alpha = come;
            Rect sheet = Sheet(), inner = Choice();
            sheet.y += (1f - come) * 30f * Paper.Unit;
            inner.y += (1f - come) * 30f * Paper.Unit;
            Paper.Lay(sheet);
            if (ahead != null) ahead.Draw(inner);
            else
            {
                choice.Draw(inner);
                Paper.Write(new Rect(sheet.x + 20f * Paper.Unit, sheet.yMax - 66f * Paper.Unit, sheet.width - 40f * Paper.Unit, 60f * Paper.Unit),
                    choice.Said, 20f, Paper.Rust);
            }
            Ui.Alpha = 1f;
        }

        private Texture2D Fall()
        {
            if (fall != null) return fall;
            const int wide = 128;
            fall = new Texture2D(wide, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[wide];
            for (int i = 0; i < wide; i++)
            {
                float left = 1f - i / (wide - 1f), soft = left * left * (3f - 2f * left);
                pixels[i] = new Color32(11, 16, 41, (byte)(170f * soft));
            }
            fall.SetPixels32(pixels);
            fall.Apply(false);
            return fall;
        }

        private void OnGUI()
        {
            if (veil <= 0f) return;
            GUI.depth = -100;
            GUI.color = new Color(.02f, .02f, .06f, veil);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            // While the first land is made there is nothing behind yet but the name.
            if (!live && leaveFor == null && sinking < 0f)
                Ui.Name(new Rect(0f, Screen.height * .4f, Screen.width, 120f * Unit), "Wildbrush", 96f * Unit, new Color(Ui.Cream.r, Ui.Cream.g, Ui.Cream.b, veil));
        }
    }
}
