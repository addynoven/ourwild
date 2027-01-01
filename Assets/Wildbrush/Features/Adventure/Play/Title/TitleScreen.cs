using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using Wildbrush.Explore;
using Wildbrush.Scenery;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The first thing one sees: the name and a few words, which answer from the first frame. Behind them comes a
    /// world made for this one time, seen from anywhere in it, in the light of the hour it is where one sits.
    /// Nothing of it is written, and it is gone as soon as one of the words has done its work.
    /// In a browser and on a phone the world is small and comes in piece by piece, over a still picture that drifts
    /// until then; a browser has no thread for the making, which is done a little each frame.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class TitleScreen : MonoBehaviour
    {
        private const float Dark = .6f, Field = 60f;
        /// <summary>Seconds the camera takes into the eyes, and how far above and behind them it starts.</summary>
        private const float Sink = 1.8f, Above = 1.1f, Behindhand = .7f;

        /// <summary>The screen's page: it stands until a word closes it, and nothing dims the picture behind it.</summary>
        private sealed class Page : IStudioPage, IStandingPage, ITouchTyping
        {
            private readonly TitleScreen title;
            public Page(TitleScreen title) => this.title = title;
            public bool Typing => title.friends != null ? title.friends.Typing : title.choice != null && title.choice.Typing;
            string ITouchTyping.Field => title.friends?.Field;
            string ITouchTyping.FieldValue => title.friends?.FieldValue ?? "";
            float ITouchTyping.FieldLine => title.friends?.FieldLine ?? 0f;
            void ITouchTyping.Typed(string words) => title.friends?.Typed(words);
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
        private LandMaking ahead;
        /// <summary>The world behind being made; and the kept adventure being read, for its day.</summary>
        private Task<Behind> making;
        private Task<AdventureState> reading;
        private TitleView view;
        private NewChoice choice;
        /// <summary>The page of one's own world, where its look is changed, while it is open.</summary>
        private bool looking;
        private static string keptLook = "";
        private Task writingLook;
        /// <summary>The sheet "Play with friends", while it is open.</summary>
        private ValleyPage friends;
        /// <summary>The page's link is followed once, not again on the way back to the title.</summary>
        private static bool followed;
        /// <summary>The settings' sheet, opened by the small word in the corner.</summary>
        private SettingsSheet settings;
        private static Rect LookWord => new Rect(Corner.x - 140f * Unit, Corner.y - Corner.height, Corner.width + 140f * Unit, Corner.height);
        private static Rect LookSheet => Paper.Middle(460f, 320f);
        private static Rect LookPlace(Rect sheet) => new Rect(sheet.x + 30f * Paper.Unit, sheet.y + 80f * Paper.Unit, 400f * Paper.Unit, 144f * Paper.Unit);
        private static Rect LookBack(Rect sheet) => new Rect(sheet.x + 130f * Paper.Unit, sheet.y + 248f * Paper.Unit, 200f * Paper.Unit, 52f * Paper.Unit);
        /// <summary>Only one's own kept world, on a game that shows more than one look.</summary>
        private bool Changeable => PcLook.Can && !StudioScreen.Touching && kept != null;
        private static Rect Corner => new Rect(Room.xMax - 220f * Unit, Room.yMax - Mathf.Max(60f * Unit, Finger), 200f * Unit, Mathf.Max(44f * Unit, Finger));
        /// <summary>The valley "Go on" leads to, or null for one's own adventure.</summary>
        private Known last;
        private bool steppedAside;
        private List<TitleWord> words;
        private Action leaveFor;
        private Texture2D fall;
        /// <summary>Still picture behind the words: while shaders build on a first start, and always where <see cref="Still"/>.</summary>
        private Texture2D first;
        /// <summary>In a browser the picture is the loading page's own, asked for again from the browser's store.</summary>
        private UnityWebRequest fetch;
        private bool fetched;

        /// <summary>The world made to stand behind the words, and what it is.</summary>
        private struct Behind
        {
            public WorldData World;
            public string What;
        }

        /// <summary>In a browser: what is left of making the world behind, and the view picked for it.</summary>
        private IEnumerator<float> growing;
        /// <summary>Milliseconds of a frame after which no further step of the making is begun.</summary>
        private const double Slice = 8;

        private const string KindKey = "title.scene", PictureKey = "title.picture";
        /// <summary>The dark behind the words, until there is a world to see.</summary>
        private float night = 1f;
        private float since, veil, veilTo, choosing, sinking = -1f;
        /// <summary>The walker whose eyes the camera is sinking into; and that a word led to one.</summary>
        private Explorer into;
        private bool toWalker;
        private float[] warm;
        private int at;
        private bool shown;
        private (int mask, CameraClearFlags clear, Color back)? seeing;
        private string said = "";

        /// <summary>The title is up, or on its way out.</summary>
        public static bool Up
        {
            get => up;
            private set => up = ShareBridge.AtTitle = value;
        }
        private static bool up;

        /// <summary>A browser or a phone: a small world, gently, over a still picture.</summary>
        private static bool Still => WebPage.InBrowser || Application.platform == RuntimePlatform.Android;

        /// <summary>Told once, when the words can be clicked (the web page waits for this).</summary>
        public Action WhenUp;
        /// <summary>The page was opened, so that its going can be noticed.</summary>
        private bool paged;
        private float born;
        /// <summary>Seconds the still picture has drifted: from the moment the menu stands, and never a leap after a halt.</summary>
        private float drift;
        /// <summary>What <c>dreamy</c> was before the title, while it is up.</summary>
        private static float? undreamt;

        /// <summary>The title alone wears the dreamy look; the rest of the game keeps its own.</summary>
        private static void Dream(bool on)
        {
            if (on) undreamt ??= Atmosphere.Look.Dreamy;
            else if (!undreamt.HasValue) return;
            float amount = on ? 1f : undreamt.Value;
            Atmosphere.Look.Read("{\"dreamy\":" + amount.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}");
            if (!on) undreamt = null;
        }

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

        /// <summary>A valley has come and is begun: its land took the place of the world behind.</summary>
        private void StepAside()
        {
            steppedAside = true;
            studio.Backdrop = false;
            Dream(false);
            Up = false;
            friends = null;
            Destroy(gameObject);
        }

        private readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        private int frames;

        /// <summary>How long the way to a title that answers took, piece by piece, for the log.</summary>
        private void Mark(string what) => Debug.Log($"TITLE: {what} at {clock.Elapsed.TotalSeconds:F1} s, frame {frames}");

        private void Begin()
        {
            string file = StartPage.Kept;
            bool kept = File.Exists(file);
            if (kept) reading = Beside(() => Read(file));
            born = Time.unscaledTime;
            var random = new System.Random(PictureSeed ?? Environment.TickCount);
            // Never the same kind of picture twice running; asked here, for only this thread may.
            TitleKind kind = TitleScene.Next(random, PictureSeed.HasValue ? -1 : PlayerPrefs.GetInt(KindKey, -1));
            if (!PictureSeed.HasValue)
            {
                PlayerPrefs.SetInt(KindKey, (int)kind);
                PlayerPrefs.Save();
            }
            // Either look by chance, by its own dice: the world made is the same.
            string look = WorldLooks.All[new System.Random((PictureSeed ?? Environment.TickCount) ^ 0x5a5a).Next(WorldLooks.All.Length)].Id;
            if (Still) Grow(kind, random);
            else
            {
                making = Beside(() =>
                {
                    WorldData world = TitleScene.Make(kind, random, out string what);
                    view = TitleScene.Pick(world, kind, random);
                    world.Look = look;
                    return new Behind { World = world, What = kind + ": " + what };
                });
                Dream(true);
            }
            Say(kept);
            studio.Show(() => new Page(this));
            paged = studio.PageOpen;
            // Also back from an adventure, where the world may take seconds: never an empty dark.
            Picture();
            if (Still || !ShaderWarm.Done) Blind();
        }

        /// <summary>A small world: on a phone made beside, in a browser a few steps a frame.</summary>
        private void Grow(TitleKind kind, System.Random random)
        {
            var made = new Made();
            var chosen = new List<TitleView>(1);
            IEnumerable<float> steps = TitleScene.Small(kind, random, made, chosen);
            Behind Done()
            {
                view = chosen[0];
                return new Behind { World = made.World, What = kind + ": small" };
            }
            if (!WebPage.InBrowser)
            {
                making = Beside(() =>
                {
                    foreach (float _ in steps) { }
                    return Done();
                });
                return;
            }
            IEnumerable<float> All()
            {
                foreach (float share in steps) yield return share;
                making = Task.FromResult(Done());
            }
            growing = All().GetEnumerator();
        }

        private void GrowSome()
        {
            // After the shaders, so that the two do not share a frame.
            if (growing == null || !ShaderWarm.Done) return;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                do
                    if (!growing.MoveNext())
                    {
                        growing = null;
                        return;
                    }
                while (clock.Elapsed.TotalMilliseconds < Slice);
            }
            catch (Exception e)
            {
                growing = null;
                Debug.LogWarning("TITLE FAILED: no world behind it: " + e);
            }
        }

        /// <summary>The still picture: the page's in a browser, else another one than last time.</summary>
        private void Picture()
        {
            if (WebPage.InBrowser)
            {
                int shownByPage = WebPage.TitlePicture;
                if (shownByPage <= 0) return;
                fetch = UnityWebRequestTexture.GetTexture(new Uri(new Uri(Application.absoluteURL), $"title-{shownByPage}.jpg"), true);
                fetch.SendWebRequest();
                return;
            }
            int number = TitleRules.Picture((float)DateTime.Now.TimeOfDay.TotalHours, PlayerPrefs.GetInt(PictureKey, -1),
                new System.Random(PictureSeed ?? Environment.TickCount));
            PlayerPrefs.SetInt(PictureKey, number);
            PlayerPrefs.Save();
            first = Resources.Load<Texture2D>("Title/title-" + number);
        }

        private void Fetched()
        {
            if (fetch == null || !fetch.isDone) return;
            if (fetch.result == UnityWebRequest.Result.Success)
            {
                first = DownloadHandlerTexture.GetContent(fetch);
                first.wrapMode = TextureWrapMode.Clamp;
                fetched = true;
            }
            else Debug.LogWarning("TITLE: no still picture: " + fetch.error);
            fetch.Dispose();
            fetch = null;
        }

        /// <summary>
        /// While the shaders are built the camera draws nothing: what it would draw lies under the dark, and its
        /// first frame would build all of them at once.
        /// </summary>
        private void Blind()
        {
            // Under the menu the camera is held and draws nothing: kept as it is then, no land would ever be seen again.
            studio.LetGoHeld?.Invoke();
            Camera camera = studio.View3;
            seeing = (camera.cullingMask, camera.clearFlags, camera.backgroundColor);
            camera.cullingMask = 0;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.02f, .02f, .06f);
        }

        private void See()
        {
            if (!seeing.HasValue) return;
            Camera camera = studio.View3;
            if (camera != null) (camera.cullingMask, camera.clearFlags, camera.backgroundColor) = seeing.Value;
            seeing = null;
        }


        private void Say(bool kept)
        {
            last = Last(kept);
            words = TitleRules.Words(kept || last != null, Together.Possible);
#if UNITY_WEBGL && !UNITY_EDITOR
            words.Remove(TitleWord.Leave); // a tab is left by closing it
#endif
            warm = new float[words.Count];
            at = 0;
        }

        /// <summary>On a thread of its own, so that the words answer meanwhile. A browser has none.</summary>
        private static Task<T> Beside<T>(Func<T> work)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { return Task.FromResult(work()); }
            catch (Exception e) { return Task.FromException<T>(e); }
#else
            return Task.Run(work);
#endif
        }

        private static AdventureState Read(string file)
        {
            WorldData world = WorldStore.Load(file);
            keptLook = world?.Look ?? "";
            return world != null && world.Blocks.TryGetValue(AdventureState.Block, out byte[] block) ? AdventureState.Read(block)
                : throw new InvalidDataException("there is no adventure in it");
        }

        /// <summary>What was begun beside is taken up when it is done.</summary>
        private void Come()
        {
            if (reading != null && reading.IsCompleted)
            {
                if (reading.Status == TaskStatus.RanToCompletion) kept = reading.Result;
                else
                {
                    Debug.LogWarning("Could not read the adventure: " + reading.Exception?.InnerException?.Message);
                    said = "The last adventure cannot be read.";
                    Say(false);
                }
                reading = null;
            }
            if (making != null && making.IsCompleted)
            {
                if (making.Status == TaskStatus.RanToCompletion)
                {
                    Behind made = making.Result;
                    // Over a still picture it comes in a piece at a time, with no bar.
                    studio.Backdrop = studio.Gently = Still;
                    try
                    {
                        studio.BeginView(made.World, new Vector3(view.X, made.World.Height(view.X, view.Z), view.Z), view.Yaw, view.Pitch, view.Distance);
                    }
                    finally { studio.Gently = false; }
                    if (view.Low)
                    {
                        view.Where(made.World, out float x, out float y, out float z);
                        studio.Walker.Put(new Vector3(x, y - Explorer.EyeHeight, z), view.Yaw, view.Pitch, true);
                    }
                    shown = true;
                    Mark($"world made ({made.What}, {(view.Low ? "on foot" : "from above")})");
                }
                else Debug.LogWarning("TITLE FAILED: no world behind it: " + making.Exception?.InnerException);
                making = null;
            }
            if (!shown) return;
            since += Mathf.Min(Time.unscaledDeltaTime, .05f);
            studio.World.Hour = PictureHour ?? TitleRules.SoftLight((float)DateTime.Now.TimeOfDay.TotalHours);
            Atmosphere.Day(studio.World.Hour);
            studio.Look(view.Yaw + TitleRules.Sway(since));
            if (view.Low)
            {
                Atmosphere.Fog(0f, 90f);
                studio.View3.fieldOfView = Field;
            }
            // Seen only when the land stands; the first frame after a change still counts none as waiting.
            // A big land comes in over the frames; it is waited for, but not for ever.
            bool coming = studio.Settling || studio.View.Waiting > 0 || studio.World.Big && studio.View.Left > 0 && since < 4f;
            if (since < .1f || (coming || !ShaderWarm.Done) && night >= 1f) return;
            if (night >= 1f)
            {
                Mark("world shown");
                See();
            }
            night = Mathf.MoveTowards(night, 0f, Mathf.Min(Time.unscaledDeltaTime, .05f) / Dark);
            if (night <= 0f) FreeFirst();
        }

        /// <summary>Once a frame under the title's page, before the adventure behind is drawn.</summary>
        private void PageTick(Keyboard keys, Mouse mouse)
        {
            if (frames++ == 0) Mark("first look");
            // Not in the first frame: the words stand before anything is built.
            else
            {
                // The loading page stays until the game has the same picture, a moment at most.
                Fetched();
                // Not before the shaders are built: until then a click would be lost in a frame that takes seconds.
                if (ShaderWarm.Done && (fetch == null || Time.unscaledTime - born > 1.5f)) TellUp();
                if (!ShaderWarm.Done)
                {
                    ShaderWarm.Step();
                    WebPage.Preparing(ShaderWarm.Share);
                    if (ShaderWarm.Done)
                    {
                        Mark("shaders built");
                        // Behind the still picture nothing of the camera's is seen.
                        if (!Still) See();
                    }
                }
            }
            if (Still && ShaderWarm.Done && WhenUp == null) drift += Mathf.Min(Time.unscaledDeltaTime, .05f);
            GrowSome();
            Come();
            if (leaveFor != null || !ShaderWarm.Done) return;
            if (!followed && friends == null)
            {
                followed = true;
                string invited = Together.Possible && WebPage.InBrowser ? ValleyPageRules.FromLink(Application.absoluteURL) : null;
                if (invited != null)
                {
                    OpenFriends();
                    friends.GoIn(invited);
                    return;
                }
            }
            if (friends != null)
            {
                bool back = keys != null && keys.escapeKey.wasPressedThisFrame;
                if (!(back ? friends.Back() : friends.Tick(keys, mouse))) CloseFriends();
                return;
            }
            if (settings != null)
            {
                if (keys != null && keys.escapeKey.wasPressedThisFrame || !settings.Tick(keys, mouse)) settings = null;
                return;
            }
            if (looking)
            {
                LookTick(keys, mouse);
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
            // Under fingers the sheet lies over the words: they are not there to touch meanwhile.
            bool covered = choice != null && choice.Compact;
            if (choice == null && clicked && Corner.Contains(point))
            {
                settings = new SettingsSheet();
                return;
            }
            if (choice == null && clicked && Changeable && LookWord.Contains(point))
            {
                looking = true;
                return;
            }
            for (int i = 0; i < words.Count; i++)
            {
                if (!covered && (moved || clicked) && WordAt(i).Contains(point))
                {
                    at = i;
                    if (clicked) Take(words[i]);
                }
                warm[i] = Mathf.MoveTowards(warm[i], i == at ? 1f : 0f, Time.unscaledDeltaTime * 6f);
            }
            if (choice != null && clicked)
            {
                Paper.Big(NewChoice.CompactWide + 20f, NewChoice.CompactHigh + 20f);
                bool back = choice.Compact && NewChoice.Back(Choice()).Contains(point);
                bool go = !back && choice.Click(Choice(), point);
                Paper.Plain();
                if (back) choice = null;
                else if (go) Ask();
            }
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

        private void TellUp()
        {
            Action tell = WhenUp;
            WhenUp = null;
            tell?.Invoke();
        }

        private void LookTick(Keyboard keys, Mouse mouse)
        {
            if (keys != null && keys.escapeKey.wasPressedThisFrame) looking = false;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;
            Vector2 p = mouse.position.ReadValue();
            var point = new Vector2(p.x, Screen.height - p.y);
            Rect sheet = LookSheet;
            if (LookBack(sheet).Contains(point)) looking = false;
            else if (LookCards.Click(LookPlace(sheet), point) is string look && look != keptLook && Written) Change(look);
        }

        private bool Written => writingLook == null || writingLook.IsCompleted;

        /// <summary>Written beside. The file keeps its time, by which "Go on" knows what was played last.</summary>
        private void Change(string look)
        {
            keptLook = look;
            string file = StartPage.Kept;
            writingLook = Task.Run(() =>
            {
                try
                {
                    DateTime played = File.GetLastWriteTimeUtc(file);
                    WorldData world = WorldStore.Load(file);
                    world.Look = look;
                    WorldStore.Save(world, file);
                    File.SetLastWriteTimeUtc(file, played);
                }
                catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException)
                {
                    Debug.LogWarning("Could not change the look: " + e.Message);
                }
            });
        }

        private void Take(TitleWord word)
        {
            // Nothing opens the file while it is written.
            if (!Written) return;
            // On a slow machine a click goes before the picture: what is still being made is dropped.
            if (Still && !shown && word != TitleWord.Leave)
            {
                growing = null;
                making = null;
            }
            switch (word)
            {
                case TitleWord.GoOn:
                    choice = null;
                    if (last == null)
                    {
                        // A 4 km land is planned first, on the sheet a new one is drawn on.
                        ahead = LandMaking.GoingOn(StartPage.Kept);
                        if (ahead != null) choosing = 0f;
                        else GoOn();
                    }
                    else
                    {
                        OpenFriends();
                        friends.GoIn(last.Code);
                    }
                    break;
                case TitleWord.NewAdventure:
                    if (choice != null) return;
                    choice = new NewChoice { Compact = StudioScreen.Touching };
                    choosing = 0f;
                    break;
                case TitleWord.Friends:
                    choice = null;
                    OpenFriends();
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

        private void OpenFriends()
        {
            said = "";
            friends = new ValleyPage(studio, StartPage.KitOf(studio), false, then => Leave(then));
        }

        private void CloseFriends()
        {
            friends.Close();
            friends = null;
        }

        /// <param name="kept">One's own adventure is there and can be read.</param>
        private static Known Last(bool kept)
        {
            if (!Together.Possible || Valley.All.Count == 0) return null;
            long own = kept ? new DateTimeOffset(File.GetLastWriteTimeUtc(StartPage.Kept)).ToUnixTimeSeconds() : 0;
            Known last = Valley.All[0];
            return ValleyPageRules.GoesToValley(own, last.Played, Valley.All.Count) ? last : null;
        }

        /// <summary>For pictures by script: the adventure they keep is this file, not the player's.</summary>
        public static void KeepIn(string path) => StartPage.KeptElsewhere = path;

        /// <summary>For pictures by script: what a player's keys would do.</summary>
        public void PictureNew() => Take(TitleWord.NewAdventure);
        public void PictureBuild() => Take(TitleWord.BuildWorld);
        public void PictureGoOn() => Take(TitleWord.GoOn);
        /// <summary>For pictures by script: the new world's sheet with this look and code, and the page that changes a look.</summary>
        public void PictureLook(string look, string code)
        {
            if (choice == null) Take(TitleWord.NewAdventure);
            choice.Picture(look, code);
        }
        public bool PictureChangeable => Changeable && Written;
        public void PictureLookPage(bool open) => looking = open;
        public void PictureChange(string look) => Change(look);

        /// <summary>For tests by script: words are up and take clicks; and where the pointer must go for two of them.</summary>
        public bool PictureReady => sinking < 0f && leaveFor == null;
        /// <summary>The world behind is there to see.</summary>
        public bool PictureShown => Still || shown && night <= 0f;
        /// <summary>For pictures by script: this world and this hour, not any and now.</summary>
        public static int? PictureSeed;
        public static float? PictureHour;
        /// <summary>For the still pictures: the world alone, without the words and the dark under them.</summary>
        public static bool PictureWordless;
        public Vector2 PictureNewAt => Pointer(WordAt(words.IndexOf(TitleWord.NewAdventure)));
        public Vector2 PictureGoOnAt => Pointer(WordAt(words.IndexOf(TitleWord.GoOn)));
        public Vector2 PictureSetOutAt => Pointer(choice.SetOut(Choice()));
        public Vector2 PictureFriendsAt => Pointer(WordAt(words.IndexOf(TitleWord.Friends)));
        /// <summary>On the sheet "Play with friends", of the title or the menu: this word, or its "code" or "name" line. Null when it is not there.</summary>
        public static Vector2? PictureSheetAt(string words) => ValleyPage.Latest?.PictureAt(words);
        public static void PictureName(string name) => Together.PlayerName = name;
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
            if (choice.Ready(File.Exists(StartPage.Kept), out int number, out string code)) ahead = new LandMaking(number, code, choice.Huge);
        }

        private void SetOut()
        {
            LandMaking land = ahead;
            land.Stop();
            if (land.World == null)
            {
                GoOn();
                return;
            }
            Season season = choice.Season;
            string look = choice.Look;
            Leave(() => StartPage.Begin(studio, land, season, look));
        }

        private void GoOn()
        {
            // Read while the dark comes down, not in one halt once it is there.
            AdventurePlay.ReadAhead(StartPage.Kept);
            Leave(() => AdventurePlay.Continue(studio, StartPage.KitOf(studio), StartPage.Kept));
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
            // Whoever does not wait for the shaders gets the picture with what is built.
            See();
            Dream(false);
            Action then = leaveFor;
            leaveFor = null;
            making = null;
            growing = null;
            reading = null;
            // An adventure takes the place of the world behind by itself.
            studio.Backdrop = false;
            if (!toWalker) End();
            studio.Gently = true;
            try
            {
                then();
                shown = false;
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Could not set out: " + e.Message);
                toWalker = false;
                End();
                studio.Tell("That adventure cannot be read", 4f);
            }
            finally { studio.Gently = false; }
            ahead = null;
            choice = null;
            if (friends != null) CloseFriends();
            into = toWalker ? studio.Walker : null;
            sinking = 0f;
            veilTo = 0f;
        }

        /// <summary>The world behind goes, with nothing written, and the studio's own is back.</summary>
        private void End()
        {
            making = null;
            shown = false;
            studio.Backdrop = false;
            // A browser and a phone show one's own world coming back under the bar, and do not halt for it.
            studio.Gently = Still;
            try { studio.EndView(); }
            finally { studio.Gently = false; }
        }

        private void Update()
        {
            // The dark holds, and the way into the eyes waits, until there is land to see.
            if (studio.Settling && !studio.Backdrop) return;
            veil = Mathf.MoveTowards(veil, veilTo, Mathf.Min(Time.unscaledDeltaTime, .05f) / Dark);
            // Someone else took the screen (a link to a visited world came in): the title is gone.
            if (paged && !studio.PageOpen && friends == null && leaveFor == null && sinking < 0f) StepAside();
            // Whatever brought the valley in, the title is not needed under it.
            else if (friends != null && leaveFor == null && sinking < 0f && AdventurePlay.Current != null) StepAside();
            else if (leaveFor != null && veil >= 1f) Exchange();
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
            if (studio.Settling && !studio.Backdrop) return;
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
            See();
            // Stepped aside, another title may stand already.
            if (!steppedAside)
            {
                Dream(false);
                Up = false;
            }
            TellUp();
            if (studio != null && !steppedAside) studio.Backdrop = false;
            growing = null;
            friends?.Close();
            ahead?.Stop();
            if (fall != null) Destroy(fall);
            FreeFirst();
        }

        private void FreeFirst()
        {
            fetch?.Dispose();
            fetch = null;
            if (first == null) return;
            if (fetched) Destroy(first);
            else Resources.UnloadAsset(first);
            first = null;
        }

        private static float Unit => Mathf.Max(.7f, Mathf.Min(Screen.height / 1080f, Screen.width / 1770f));

        private static float Finger => Paper.Finger;

        /// <summary>What the words may use: under fingers the screen without its notch.</summary>
        private static Rect Room
        {
            get
            {
                var all = new Rect(0f, 0f, Screen.width, Screen.height);
                Rect safe = Screen.safeArea;
                return !StudioScreen.Touching || safe.width <= 0f || safe.height <= 0f ? all
                    : new Rect(safe.x, Screen.height - safe.yMax, safe.width, safe.height);
            }
        }

        /// <summary>The words' left edge. A browser does not tell of the notch, so there they keep a notch's width free.</summary>
        private static float Left => Room.x + (StudioScreen.Touching && WebPage.InBrowser
            ? Mathf.Max(Room.width * .075f, 64f * StudioScreen.TouchRatio) : Room.width * .075f);

        /// <summary>Room for the small line under "Go on".</summary>
        private static float Under => Mathf.Max(26f * Unit, Finger * .45f);

        private Rect WordAt(int i)
        {
            // Under a finger the words stand further apart, and begin higher so that all of them fit.
            bool finger = StudioScreen.Touching, goOn = words[0] == TitleWord.GoOn;
            float u = Unit, pitch = finger ? Mathf.Max(66f * u, Finger + 2f) : 66f * u, under = goOn ? Under : 0f;
            float y = (finger ? TitleRules.Top(Room.y, Room.height, words.Count, pitch, under) : Screen.height * .46f) + i * pitch;
            // "Go on" has its small line under it.
            if (i > 0) y += under;
            return new Rect(Left, y, Mathf.Max(380f * u, Finger * 7f), finger ? pitch - 2f : 54f * u);
        }

        private static Rect Sheet()
        {
            if (StudioScreen.Touching) return Paper.Middle(NewChoice.CompactWide + 20f, NewChoice.CompactHigh + 20f);
            float u = Paper.Unit, wide = (NewChoice.Wide + 40f) * u, high = (NewChoice.High + 60f) * u;
            Rect room = Room;
            return new Rect(room.xMax - wide - 60f * u, room.center.y - high * .5f, wide, high);
        }

        private static Rect Choice()
        {
            Rect sheet = Sheet();
            float u = Paper.Unit;
            return StudioScreen.Touching
                ? new Rect(sheet.x + 10f * u, sheet.y + 10f * u, NewChoice.CompactWide * u, NewChoice.CompactHigh * u)
                : new Rect(sheet.x + 20f * u, sheet.y + 20f * u, NewChoice.Wide * u, NewChoice.High * u);
        }

        private void PageDraw()
        {
            if (leaveFor != null && veil >= 1f) return;
            float u = Unit;
            Ui.Alpha = 1f;
            if (night > 0f)
            {
                if (first != null)
                {
                    if (Event.current.type == EventType.Repaint)
                    {
                        (float px, float py, float wide, float high) = TitleRules.Cover(Screen.width, Screen.height,
                            first.width, first.height, drift);
                        GUI.color = new Color(1f, 1f, 1f, night);
                        // A rectangle is laid on whole pixels, and a slow drift would go in jerks: the part shown moves instead.
                        GUI.DrawTextureWithTexCoords(new Rect(0f, 0f, Screen.width, Screen.height), first,
                            new Rect(-px / wide, 1f - (Screen.height - py) / high, Screen.width / wide, Screen.height / high), true);
                        GUI.color = Color.white;
                    }
                }
                else Ui.Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(.02f, .02f, .06f, night));
            }
            if (PictureWordless) return;
            // A soft dark that fades to nothing, so that the words read on bright mist too.
            Ui.Picture(new Rect(0f, 0f, Screen.width * .55f, Screen.height), Fall(), Color.white);
            float x = Left, finger = Finger;
            bool touch = StudioScreen.Touching;
            // The mark is three words tall; under fingers it stands right over the first word.
            float named = Mathf.Max(96f * u, finger * 1.2f), top = WordAt(0).y;
            Texture2D mark = Ui.Picture("mark");
            (float markY, float markHigh) = TitleRules.Mark(Room.y, top, touch ? top : Screen.height * .24f + 60f * u, named * 3f, 6f * u);
            Ui.Picture(new Rect(x, markY, markHigh * mark.width / mark.height, markHigh), mark, Color.white);
            if (!ShaderWarm.Done)
            {
                // The words come when they can answer. Long only once, after the game or the driver is new.
                Rect line = WordAt(0);
                float wide = Mathf.Min(360f * u + finger * 2f, line.width);
                Ui.Fill(new Rect(line.x, line.y + 14f * u, wide, 4f * u), new Color(1f, .96f, .88f, .22f));
                Ui.Fill(new Rect(line.x, line.y + 14f * u, wide * ShaderWarm.Share, 4f * u), Ui.Cream);
                Ui.Label(new Rect(line.x, line.y + 26f * u, wide * 1.6f, Mathf.Max(34f * u, finger * .5f)), "Mixing the colours. The first start takes longest.",
                    Mathf.Max(20f * u, finger * .36f), Ui.Cream, TextAnchor.MiddleLeft);
                return;
            }
            for (int i = 0; i < words.Count; i++)
            {
                Rect box = WordAt(i);
                box.x += warm[i] * 8f * u;
                Ui.Name(box, TitleRules.Text(words[i]), Mathf.Max(33f * u, finger * .6f), Color.Lerp(Ui.Cream, Ui.Gold, warm[i]), TextAnchor.MiddleLeft);
                if (words[i] != TitleWord.GoOn) continue;
                string under = last != null ? ValleyPageRules.Short(last.Title) : kept != null ? TitleRules.Kept(kept.Day, kept.Played) : null;
                if (under != null)
                    Ui.Label(new Rect(box.x, box.yMax - 4f * u, box.width, Under), under, Mathf.Max(19f * u, finger * .36f), Ui.Cream, TextAnchor.MiddleLeft);
            }
            if (choice == null && ahead == null && friends == null && settings == null && !looking)
            {
                Ui.Name(Corner, "Settings", Mathf.Max(24f * u, finger * .4f), Ui.Cream, TextAnchor.MiddleRight);
                if (Changeable) Ui.Name(LookWord, "Your world\u2019s look", 24f * u, Ui.Cream, TextAnchor.MiddleRight);
            }
            if (looking)
            {
                Rect page = LookSheet;
                Paper.Lay(page);
                Paper.Write(new Rect(page.x, page.y + 16f * Paper.Unit, page.width, 52f * Paper.Unit), "Your world", 36f, Paper.Ink, TextAnchor.MiddleCenter, true);
                LookCards.Draw(LookPlace(page), keptLook);
                Paper.Word(LookBack(page), "Back", 28f, false);
                return;
            }
            if (settings != null)
            {
                settings.Draw();
                return;
            }
            if (said.Length > 0)
            {
                // Under fingers the words reach the foot of the screen: what is said stands between them and "Settings".
                float line = Mathf.Max(30f * u, finger * .5f);
                Rect at = touch ? new Rect(Corner.x - Room.width * .5f, Corner.center.y - line * .5f, Room.width * .5f, line) : new Rect(x, Screen.height * .86f, 500f * u, line);
                Ui.Label(at, said, Mathf.Max(20f * u, finger * .36f), Ui.Cream, touch ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
            }
            if (friends != null)
            {
                friends.Draw();
                return;
            }
            if (choice == null && ahead == null) return;
            // The sheet turns up softly from below.
            choosing = Mathf.MoveTowards(choosing, 1f, Event.current.type == EventType.Repaint ? Time.unscaledDeltaTime * 3.5f : 0f);
            float come = 1f - (1f - choosing) * (1f - choosing);
            Ui.Alpha = come;
            Paper.Big(NewChoice.CompactWide + 20f, NewChoice.CompactHigh + 20f);
            Rect sheet = Sheet(), inner = Choice();
            sheet.y += (1f - come) * 30f * Paper.Unit;
            inner.y += (1f - come) * 30f * Paper.Unit;
            Paper.Lay(sheet);
            if (ahead != null) ahead.Draw(inner);
            else
            {
                choice.Draw(inner);
                if (choice.Compact) Paper.Word(NewChoice.Back(inner), "Back", 24f, false);
                else
                    Paper.Write(new Rect(sheet.x + 20f * Paper.Unit, sheet.yMax - 66f * Paper.Unit, sheet.width - 40f * Paper.Unit, 60f * Paper.Unit),
                        choice.Said, 20f, Paper.Rust);
            }
            Paper.Plain();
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
            if (veil <= 0f || studio.Settling && !studio.Backdrop) return;
            GUI.depth = -100;
            GUI.color = new Color(.02f, .02f, .06f, veil);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }
}
