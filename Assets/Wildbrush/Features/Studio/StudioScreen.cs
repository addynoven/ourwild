using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Explore;
using Wildbrush.Land;
using Wildbrush.Scenery;
using Wildbrush.Wildlife;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    /// <summary>Painting from above, the glide down, walking, and back: wires pointer to world to picture.</summary>
    public sealed partial class StudioScreen : MonoBehaviour
    {
        private const float DownTime = 2f, UpTime = 1.4f;
        private const float RebuildEvery = .08f, WalkField = 60f, BigSaveAfter = 3f;
        // A closing tab gives no time to write: in a browser what is painted is kept at once.
        private static readonly float RememberEvery = WebPage.InBrowser ? 4f : 10f, SaveAfter = WebPage.InBrowser ? 0f : 1.5f;

        private static readonly string PhotoHelp = WebPage.InBrowser ? "  ·  P photo" : "";
        private static readonly string VisitHelp = WebPage.InBrowser ? "K keeps this world  ·  " : "";
        public WorldData World { get; private set; }
        public CabinLife Life => life;
        public Herd Herd { get; private set; }
        public WorldView View { get; private set; }
        public OrbitCamera Orbit { get; private set; }
        /// <summary>The line of keys: on by default over the painting, only when asked for while walking.</summary>
        public bool HelpShown => Walker != null ? Coach.Always : help;
        public Explorer Walker { get; private set; }
        public Tool Tool { get; private set; } = Tool.Forest;
        public float Radius { get; private set; } = 10f;
        /// <summary>True while the camera is on its way down or up.</summary>
        public bool Moving => travel >= 0f;

        private readonly CabinLife life = new CabinLife();
        private Painting brush;
        private WildlifeView creatures;
        private SeaLifeView sea;
        private StudioSounds sounds;
        /// <summary>The film's hand on the brush, and its feet: null when a player plays.</summary>
        public Vector3? Hand { get; set; }
        public Controls? Drive { get; set; }
        private readonly DayClock clock = new DayClock();
        private const float HoldToStop = 1f, FallAsleep = 1.4f, Wake = 1.8f;
        private float timeHeld = -1f, sleeping = -1f, sayUntil;
        private string said;
        private bool woken;
        private GUIStyle small;

        /// <summary>0 to 1: how far the picture has faded for sleep.</summary>
        public float Veil => sleeping < 0f ? 0f : sleeping < FallAsleep ? sleeping / FallAsleep : 1f - (sleeping - FallAsleep) / Wake;
        private BrushRing ring;
        private Toolbar toolbar;
        private Camera view;
        private string savePath;
        private Area changed;
        private float lastRebuild, rememberAt, saveAt = -1f, travel = -1f;
        private bool help = true, climbing;
        private Vector3 fromPosition;
        private Quaternion fromLook;
        private float fromField;
        private Vector3? aim;
        private string hint;
        private float hintShown;
        private float turn, nextRing, nextDuck;
        /// <summary>How far the mouse turns the walker, 1 as made.</summary>
        public static float LookSpeed = 1f;
        public bool Muted => sounds != null && sounds.Muted;
        public void ToggleMute() => sounds?.ToggleMute();
        /// <summary>No words on screen (the film).</summary>
        public bool Quiet { get; set; }
        /// <summary>For the picture tour: of all words only the adventure's own drawing.</summary>
        internal bool OnlyAdventure;

        public static StudioScreen Open(Kit kit, Camera camera, string savePath, bool rememberVolume = true,
            WorldData visiting = null)
        {
            var studio = new GameObject("Studio").AddComponent<StudioScreen>();
            studio.visit = visiting;
            studio.Visiting = visiting != null;
            // A test run that leaves the volume alone leaves what was learned alone too.
            studio.keepCoach = rememberVolume;
            studio.Begin(kit, camera, savePath);
            studio.sounds = new StudioSounds(studio.World, rememberVolume);
            studio.Herd.Flushed += studio.Flew;
            if (studio.Visiting) studio.StepIn();
            return studio;
        }

        private void Begin(Kit kit, Camera camera, string path)
        {
            view = camera;
            view.nearClipPlane = .1f;
            savePath = path;
            World = visit ?? LoadOrNew();
            view.farClipPlane = World.Big ? 4000f : 1500f;
            brush = new Painting(World);
            View = new WorldView(kit, World);
            Orbit = new OrbitCamera(camera, World);
            ring = new BrushRing();
            toolbar = new Toolbar();
            Herd = new Herd(World, World.Seed);
            creatures = new WildlifeView(kit, World, Herd);
            creatures.Show(false);
            sea = new SeaLifeView(kit);
            ShowSeason();
            QuietKeys();
            Spray.Struck += Struck;
            Frame();
            View.Finish(Orbit.Target, view, false);
            WebPage.OnHide(gameObject.name);
            WebPage.TouchReady(gameObject.name);
        }

        internal void Say(string words, float seconds)
        {
            said = words;
            sayUntil = Time.unscaledTime + seconds;
        }

        /// <summary>The clock runs while painting and walking; T moves it on, holding T stops it.</summary>
        private void Time_(Keyboard keys)
        {
            if (keys != null && May(Power.Time))
            {
                if (keys.tKey.wasPressedThisFrame) timeHeld = 0f;
                if (timeHeld >= 0f && keys.tKey.isPressed && (timeHeld += Time.unscaledDeltaTime) >= HoldToStop)
                {
                    timeHeld = -1f;
                    World.Stopped = !World.Stopped;
                    said = World.Stopped ? "time stands still" : "time runs again";
                    sayUntil = Time.unscaledTime + 2.5f;
                    saveAt = Time.unscaledTime;
                }
                if (timeHeld >= 0f && keys.tKey.wasReleasedThisFrame)
                {
                    timeHeld = -1f;
                    clock.Next(World);
                    saveAt = Time.unscaledTime + SaveAfter + DayClock.GlideSeconds;
                }
            }
            clock.Tick(World, Time.deltaTime);
            Atmosphere.Day(World.Hour);
        }

        /// <summary>Close one's eyes in the bed and wake at seven.</summary>
        public void GoToSleep()
        {
            sleeping = 0f;
            woken = false;
        }

        private void Sleep()
        {
            sleeping += Time.deltaTime;
            if (!woken && sleeping >= FallAsleep)
            {
                woken = true;
                clock.Sleep(World);
                Adventure?.Slept();
                saveAt = Time.unscaledTime;
            }
            if (sleeping >= FallAsleep + Wake) sleeping = -1f;
            view.transform.SetPositionAndRotation(Walker.Eye, Quaternion.Euler(Walker.Pitch, Walker.Yaw, 0));
        }

        /// <summary>The next point of a scripted stroke.</summary>
        public void Draw(Tool tool, float radius, Vector2 at, bool began)
        {
            Tool = tool;
            Radius = radius;
            Hand = new Vector3(at.x, Mathf.Max(World.Height(at.x, at.y), 0f), at.y);
            Stroke(began ? brush.Begin(tool, radius, at.x, at.y) : brush.Extend(at.x, at.y), began);
        }

        /// <summary>Take a tool in hand without painting (the pictures of the toolbar).</summary>
        public void Take(Tool tool)
        {
            Tool = tool;
            Settle(); // its sliders
        }

        public void Lift()
        {
            brush.End();
            Hand = null;
        }

        /// <summary>Back to untouched land (the film paints it again).</summary>
        public void Wipe()
        {
            World.Clear();
            World.Left = null;
            Herd.Animals.Clear();
            Walker = null;
            travel = -1f;
            ShowWorld();
        }

        /// <summary>Set the high birds here (the film).</summary>
        public void Birds(Vector3 at, float yaw) => creatures.Send(at, yaw);

        private void Flew(Vector3 from)
        {
            if (Walker != null) sounds.Flew(from, Walker.Position, Walker.Yaw);
        }

        private WorldData LoadOrNew()
        {
            try
            {
                WorldData saved = WorldStore.Load(savePath);
                if (saved != null) return saved;
            }
            catch (Exception e) when (!(e is OutOfMemoryException)) // whatever is wrong with it, a new world starts
            {
                // Keep the unreadable file aside, so that saving does not write over it.
                string aside = savePath + ".unreadable";
                Debug.LogWarning($"Could not read the saved world, moving it to {aside}: {e.Message}");
                File.Copy(savePath, aside, true);
            }
            return new WorldData(UnityEngine.Random.Range(1, 100000));
        }

        /// <summary>The thread that is writing the world, or the last one that did.</summary>
        private Task writing = Task.CompletedTask;

        private void Save()
        {
            // One at a time: this is the last word, and whoever reads the file next finds a whole one.
            writing.Wait();
#if UNITY_WEBGL && !UNITY_EDITOR
            DropPieces(); // what follows is newer, and whole
#endif
            // Parts that have not begun would write themselves down empty.
            if (entering != null) return;
            saveAt = -1f;
            if (Visiting || Frozen) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(savePath));
                Adventure?.Keep();
                WorldStore.Save(World, savePath);
                WebPage.Flush();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Could not save the world: " + e.Message);
            }
        }

        /// <summary>
        /// The same without a halt, for the big world of an adventure: packing its maps takes a sixth of a second, every
        /// ten seconds and after everything one picks up. Nobody draws there, so a thread can do it while one walks on.
        /// </summary>
        private void SaveBeside()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (pieces != null) return; // still due: right after this one
#endif
            if (!writing.IsCompleted) return; // still due: right after this one
            saveAt = -1f;
            if (Visiting || Frozen) return;
            long from = Cost.Start();
            Adventure?.Keep();
            WorldData now = World.Beside();
            string path = savePath;
#if UNITY_WEBGL && !UNITY_EDITOR
            // A browser has no threads: the file is written a few milliseconds a frame (WriteOn).
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            pieces = WorldStore.Writing(now, path).GetEnumerator();
#else
            writing = Task.Run(() =>
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    WorldStore.Save(now, path);
                }
                catch (Exception e) // nobody else would hear of it
                {
                    Debug.LogWarning("Could not save the world: " + e);
                }
            });
#endif
            Cost.Stop("saving, what the frame waits for", from);
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        private const double WritingAFrame = 4; // milliseconds
        private System.Collections.Generic.IEnumerator<bool> pieces;

        private void WriteOn()
        {
            if (pieces == null) return;
            try
            {
                if (WorldStore.Step(pieces, WritingAFrame)) return;
                DropPieces();
                WebPage.Flush();
            }
            catch (Exception e) when (!(e is OutOfMemoryException))
            {
                DropPieces();
                Debug.LogWarning("Could not save the world: " + e);
            }
        }

        private void DropPieces()
        {
            pieces?.Dispose(); // closes the unfinished file; the saved one is untouched
            pieces = null;
        }
#endif

        private void OnApplicationQuit()
        {
            brush.End();
            if (Walker != null && !climbing) World.Left = Walker.Leaving;
            Save();
        }

        /// <summary>The tab is being hidden or closed; in a browser there is no other warning.</summary>
        public void PageHidden()
        {
            if (Walker != null && !climbing) World.Left = Walker.Leaving;
            Save();
        }

        private void Update()
        {
            Cost.Frame();
            long from = Cost.Start();
            Live();
            Cost.Stop("= update in all", from);
        }

        private void Live()
        {
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            FingerPointer();
            // A page takes the keys and the pointer, and the world holds still behind it.
            bool paged = PlanningAhead || RunPage(keys, mouse);
            if (entering != null)
            {
                EnterSlice();
                return;
            }
            // To the browser nobody walks while a page is up: its "click to go on" would lie over it.
            WebPage.Walking(Walker != null && !climbing && !PageOpen);
            if (!paged)
            {
                if (keys != null && keys.hKey.wasPressedThisFrame)
                {
                    if (Walker == null) help = !help;
                    else
                    {
                        Coach.Always = !Coach.Always;
                        KeepCoach();
                    }
                }
                if (keys != null && keys.oKey.wasPressedThisFrame) NextSeason();
                if (Visiting && keys != null && keys.kKey.wasPressedThisFrame) WebPage.Keep();
                Time_(keys);
            }
            GlideSeason();
            // The panel closes on Escape and when the walker sets off; with fingers the buttons do it.
            if (sky && (PageOpen || Moving || sleeping >= 0f || !Touching && keys != null && keys.escapeKey.wasPressedThisFrame)) sky = false;
            if (paged || Settling) { }
            else if (Moving) Travel(keys);
            else if (sleeping >= 0f) Sleep();
            else if (Walker != null) Walk(keys, mouse);
            else Paint(keys, mouse);

            // The key or click that shut a page is not also the adventure's.
            long from = Cost.Start();
            AdventureTick(paged || Settling ? null : keys, paged || Settling ? null : mouse);
            Cost.Stop("= adventure in all", from);
            if (!changed.Empty && (!brush.Stroking || Time.time - lastRebuild >= RebuildEvery))
            {
                View.Touch(changed);
                changed = new Area();
                lastRebuild = Time.time;
            }
            bool low = Walker != null;
            Vector3 focus = low ? Walker.Position : Orbit.Target;
            view.farClipPlane = World.Big ? 4000f : 1500f;
            from = Cost.Start();
            if (Settling && low) BuildSlice();
            else View.Tick(focus, view, low && !Moving, Backdrop ? 1 : 6, low && Walker.Indoors);
            Cost.Stop("land and forest", from);
            if (low) life.Tick(World, focus.x, focus.y, focus.z, Mathf.Min(Time.deltaTime, .05f));
            View.Live(life, focus, low);
            View.Things(low ? Walker.Rowing : 0, low ? Walker.Stroke : 0f, low ? Walker.Pull : 0f);
            Ripples();
            Hint(Time.unscaledDeltaTime);
            sounds.OwnOwls = Adventure != null;
            sounds.Tick(Time.deltaTime, focus, low ? Walker.Yaw : Orbit.Yaw, Walker, life, Atmosphere.Night);
            Tracks();
            creatures.Show(low);
            sea.Show(true);
            // From above the gulls are seen too; nobody is down there to scare them.
            if (!low) sea.Tick(World, focus, null, World.Hour, Mathf.Min(Time.deltaTime, .05f), Scenery.Quality.Step, false);
            if (low)
            {
                float step = Mathf.Min(Time.deltaTime, .05f);
                Herd.Hour = World.Hour;
                Herd.Tick(focus, step);
                creatures.Tick(focus, step);
                Vector3? boat = null;
                if (Walker.Rowing > 0)
                {
                    Thing rowed = World.Things[Walker.Rowing - 1];
                    boat = new Vector3(rowed.X, WorldData.WaterLevel, rowed.Z);
                }
                Vector3? call = sea.Tick(World, focus, boat, Herd.Hour, step, Scenery.Quality.Step);
                if (call.HasValue) sounds.Gull(call.Value, focus, Walker.Yaw);
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            WriteOn();
#endif
            if (saveAt >= 0f && Time.unscaledTime >= saveAt && !brush.Stroking)
            {
                // Nobody draws on foot, so a large world may be written beside the walking.
                if (Adventure != null || World.Big && Walker != null && !climbing) SaveBeside();
                else Save();
            }
            TellPage();
        }

        private void Struck(Vector3 from, float strength)
        {
            bool low = Walker != null;
            sounds.Wave(from, strength, low ? Walker.Position : Orbit.Target, low ? Walker.Yaw : Orbit.Yaw);
        }

        private void OnDestroy()
        {
            Spray.Struck -= Struck;
            ShutPage();
        }

        /// <summary>Rings where the walker wades, the boat and its oars dip, and ducks paddle.</summary>
        private void Ripples()
        {
            float now = Time.time;
            if (Walker != null && now >= nextRing)
            {
                Vector3 at = Walker.Position;
                if (Walker.Rowing > 0)
                {
                    Thing boat = World.Things[Walker.Rowing - 1];
                    Things.Way(boat.Yaw, out float x, out float z);
                    if (Mathf.Abs(Walker.BoatSpeed) > .25f)
                    {
                        // The wake behind, and where the two blades dip.
                        View.Ripple(boat.X - x * 1.7f, boat.Z - z * 1.7f, Mathf.Clamp01(Mathf.Abs(Walker.BoatSpeed)));
                        if (Walker.Stroke < .45f)
                        {
                            View.Ripple(boat.X + z * 2.2f, boat.Z - x * 2.2f, .6f);
                            View.Ripple(boat.X - z * 2.2f, boat.Z + x * 2.2f, .6f);
                        }
                    }
                    nextRing = now + .45f;
                }
                else if (Walker.Grounded && at.y < WorldData.WaterLevel - .02f && (at - lastWade).sqrMagnitude > .1f)
                {
                    View.Ripple(at.x, at.z, .8f);
                    lastWade = at;
                    nextRing = now + .35f;
                }
            }
            if (Walker == null || now < nextDuck) return;
            nextDuck = now + 1.1f;
            foreach (Animal duck in Herd.Animals)
                if (duck.Kind == Kind.Duck && duck.Mood != Mood.Flying)
                    View.Ripple(duck.At.x, duck.At.z, .45f);
        }

        private Vector3 lastWade;

        private void Changed(Area area)
        {
            if (area.Empty) return;
            changed.Add(area);
            // Writing a large world halts the picture for a moment: wait till the hand rests.
            saveAt = Time.unscaledTime + (World.Big ? Mathf.Max(SaveAfter, BigSaveAfter) : SaveAfter);
        }

        private void Paint(Keyboard keys, Mouse mouse)
        {
            if (keys != null) ReadKeys(keys);
            aim = null;
            if (Quiet) aim = Hand;
            else if (mouse != null) ReadMouse(mouse);
            Orbit.Tick(Time.deltaTime);
            Frame();
            // A finger has no hover: once it lifts, its ring goes.
            bool lifted = Touching && !Quiet && (mouse == null || !mouse.leftButton.isPressed);
            if (aim.HasValue && !Shutter && !lifted)
            {
                ring.Show(World, aim.Value, Brushes.Of(Tool.Kind).Ring(Tool, Radius), .0022f * Orbit.Distance);
            }
            else ring.Hide();
        }

        private void Frame()
        {
            Orbit.Target.y = Mathf.Max(World.Height(Orbit.Target.x, Orbit.Target.z), 0f);
            Orbit.Pose(out Vector3 position, out Quaternion look);
            view.transform.SetPositionAndRotation(position, look);
            view.fieldOfView = OrbitCamera.Field;
            Atmosphere.Fog(1f, Orbit.Distance);
        }

        private void ReadKeys(Keyboard keys)
        {
            if (ShapingKeys(keys)) return;
            if (keys.ctrlKey.isPressed)
            {
                if (keys.zKey.wasPressedThisFrame) Undo();
                if (keys.yKey.wasPressedThisFrame) Redo();
                return;
            }
            // The number keys follow the toolbar from the left; the last tool, erase, is E.
            for (int i = 0; i < Tool.Bar.Count - 1; i++)
                if (keys[Key.Digit1 + i].wasPressedThisFrame)
                    // The things key again goes round pier, boat and lighthouse.
                    Tool = Tool.Kind == ToolKind.Thing && Tool.SameButton(Tool.Bar[i])
                        ? Tool.Place(Tool.Built[((int)Tool.Thing + 1) % Tool.Built.Count])
                        : Tool.Bar[i];
            if (Tool.Kind == ToolKind.Thing && keys.qKey.wasPressedThisFrame)
            {
                turn = (turn + (keys.shiftKey.isPressed ? -22.5f : 22.5f)) % 360f;
                brush.Turn = turn;
                Say(ThingRules.Of(Tool.Thing).Name + " turned " + Mathf.RoundToInt(turn) + "°", 1.5f);
            }
            if (keys.eKey.wasPressedThisFrame) Tool = Tool.Erase;
            if (keys.leftBracketKey.wasPressedThisFrame) Radius = Mathf.Max(Painting.MinRadius, Radius / 1.25f);
            if (keys.rightBracketKey.wasPressedThisFrame) Radius = Mathf.Min(Painting.MaxRadius, Radius * 1.25f);
            if (keys.rKey.wasPressedThisFrame)
            {
                brush.End();
                World.Seed = UnityEngine.Random.Range(1, 100000);
                View.Load(World);
                saveAt = Time.unscaledTime + SaveAfter;
            }
            var slide = new Vector2(
                (keys.dKey.isPressed || keys.rightArrowKey.isPressed ? 1 : 0) - (keys.aKey.isPressed || keys.leftArrowKey.isPressed ? 1 : 0),
                (keys.wKey.isPressed || keys.upArrowKey.isPressed ? 1 : 0) - (keys.sKey.isPressed || keys.downArrowKey.isPressed ? 1 : 0));
            if (slide != Vector2.zero) Orbit.Pan(slide * (500f * Time.unscaledDeltaTime));
            if (keys.spaceKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame) StepIn(keys.shiftKey.isPressed);
        }

        private void ReadMouse(Mouse mouse)
        {
            Vector2 at = mouse.position.ReadValue();
            Vector2 moved = mouse.delta.ReadValue();
            if (mouse.rightButton.isPressed) Orbit.Turn(moved);
            if (mouse.middleButton.isPressed) Orbit.Pan(-moved);
            float wheel = mouse.scroll.ReadValue().y;
            if (wheel != 0f) Orbit.Zoom(Mathf.Sign(wheel));
            if (Moving) return;

            // With fingers the page has the buttons, and every touch of the picture is the land's.
            if (!Touching && (SkyTakes(at, mouse.leftButton.wasPressedThisFrame) || ButtonsTake(mouse, at))) return;
            if (!Touching && PanelTakes(mouse, at)) return;
            Tool picked = default;
            bool onBar = !Touching && toolbar.Over(at, out picked);
            if (!onBar && OnLand(at, out Vector3 point)) aim = point;
            if (mouse.leftButton.wasPressedThisFrame && !mouse.rightButton.isPressed)
            {
                if (onBar) Tool = picked;
                else if (aim.HasValue)
                {
                    Area made = brush.Begin(Tool, Radius, aim.Value.x, aim.Value.z);
                    if (made.Empty && Tool.Kind == ToolKind.Thing)
                        Say(ThingRules.Of(Tool.Thing).Refusal, 2.5f);
                    Stroke(made, true);
                }
            }
            else if (mouse.leftButton.isPressed && brush.Stroking && aim.HasValue)
                Stroke(brush.Extend(aim.Value.x, aim.Value.z), false);
            if (!mouse.leftButton.isPressed && brush.Stroking) brush.End();
            ShapingMouse(mouse);
        }

        private void Stroke(Area area, bool began)
        {
            if (!area.Empty) sounds.Painted(Tool, began);
            Changed(area);
        }

        /// <summary>Where the pointer's ray first meets the land or the water.</summary>
        public bool OnLand(Vector2 screen, out Vector3 point)
        {
            Ray ray = view.ScreenPointToRay(screen);
            float last = 0f;
            // From high over a large world the land is much further off.
            float reach = World.Big ? 4000f : 700f;
            for (float t = 1f; t < reach; t += Mathf.Max(.8f, t * .006f))
            {
                Vector3 p = ray.GetPoint(t);
                if (p.y <= Mathf.Max(World.Height(p.x, p.z), WorldData.WaterLevel))
                {
                    for (int i = 0; i < 8; i++)
                    {
                        float mid = (last + t) * .5f;
                        p = ray.GetPoint(mid);
                        if (p.y <= Mathf.Max(World.Height(p.x, p.z), WorldData.WaterLevel)) t = mid;
                        else last = mid;
                    }
                    point = ray.GetPoint(t);
                    return new Vector2(point.x, point.z).magnitude <= World.WalkRadius;
                }
                last = t;
            }
            point = default;
            return false;
        }

        /// <summary>Where a tool's icon is on screen, y from the bottom (used to click it in the tour).</summary>
        public Vector2 ToolSpot(Tool tool) => Toolbar.Centre(tool);

        /// <summary>Lay one tool over many spots at once (used to measure a full forest).</summary>
        public void Cover(Tool tool, float radius, float within, float gap)
        {
            for (float x = -within; x <= within; x += gap)
            for (float z = -within; z <= within; z += gap)
            {
                if (x * x + z * z > within * within) continue;
                Changed(brush.Begin(tool, radius, x, z));
                brush.End();
            }
        }

        /// <summary>Show the world as it now is, all at once (scripted pictures).</summary>
        public void ShowWorld()
        {
            View.Load(World);
            View.Finish(Orbit.Target, view, false);
        }

        /// <summary>
        /// Glide down: back to where one left, or (the first time, or with Shift) to the ring, facing
        /// the way the view faced.
        /// </summary>
        public void StepIn(bool atRing = false)
        {
            // An adventure's walker stays: a new one would know neither the cabin's floors nor the story's rules.
            if (!May(Power.MapTravel)) return;
            brush.End();
            Walker = !atRing && World.Left.HasValue
                ? new Explorer(World, World.Left.Value, life)
                : new Explorer(World, aim ?? Orbit.Target, Orbit.Yaw, life);
            // A phone shows none on foot (ForestCards).
            if (!PhoneLook.On) Walker.Boulders = new Boulders(World).Round;
            ring.Hide();
            Depart(false);
            Hold(true);
        }

        public void StepOut()
        {
            if (Walker == null || !May(Power.Paint)) return;
            World.Left = Walker.Leaving;
            saveAt = Time.unscaledTime;
            Orbit.Place(Walker.Yaw, 34f, 80f, Walker.Position);
            Depart(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void Depart(bool up)
        {
            climbing = up;
            travel = 0f;
            fromPosition = view.transform.position;
            fromLook = view.transform.rotation;
            fromField = view.fieldOfView;
        }

        private void Travel(Keyboard keys)
        {
            travel += Time.deltaTime / (climbing ? UpTime : DownTime);
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(travel));
            Vector3 to;
            Quaternion look;
            float field;
            if (climbing)
            {
                Orbit.Pose(out to, out look);
                field = OrbitCamera.Field;
            }
            else
            {
                to = Walker.Eye;
                look = Quaternion.Euler(Walker.Pitch, Walker.Yaw, 0);
                field = WalkField;
            }
            // Drop early and level out at the end, so the last metres are a glide over the ground.
            Vector3 position = Vector3.Lerp(fromPosition, to, t);
            position.y = Mathf.Lerp(fromPosition.y, to.y, climbing ? t * t : 1f - (1f - t) * (1f - t));
            position.y = Mathf.Max(position.y, Mathf.Max(World.Height(position.x, position.z), WorldData.WaterLevel) + 1f);
            view.transform.SetPositionAndRotation(position, Quaternion.Slerp(fromLook, look, t));
            view.fieldOfView = Mathf.Lerp(fromField, field, t);
            Atmosphere.Fog(climbing ? t : 1f - t, Vector3.Distance(position, to) + (climbing ? Orbit.Distance * t : 0f));
            if (travel < 1f) return;
            travel = -1f;
            if (climbing) Walker = null;
            else
            {
                View.Light(Walker.Position);
                Arrived();
            }
        }

        private void Walk(Keyboard keys, Mouse mouse)
        {
            if (keys != null && keys.tabKey.wasPressedThisFrame && !Visiting && Adventure == null)
            {
                StepOut();
                return;
            }
            if (Drive.HasValue) Walker.Step(Drive.Value, Time.deltaTime);
            else if (Touching) FingerWalk();
            else
            {
                // The player's own mouse speed: this frame's movement is made larger or smaller before it is read.
                if (mouse != null && LookSpeed != 1f) UnityEngine.InputSystem.LowLevel.InputState.Change(mouse.delta, mouse.delta.ReadValue() * LookSpeed);
                Walker.Tick(keys, mouse, Time.deltaTime);
            }
            if (keys != null && keys.eKey.wasPressedThisFrame) PressE();
            view.transform.SetPositionAndRotation(Walker.Eye, Quaternion.Euler(Walker.Pitch, Walker.Yaw, 0));
            view.fieldOfView = WalkField * Walker.Zoom;
            // Up in the air the fog draws back, so the forest below is still there.
            Vector3 at = Walker.Position;
            World.See(at.x, at.z);
            float height = at.y - Mathf.Max(World.Height(at.x, at.z), WorldData.WaterLevel);
            Atmosphere.Fog(Mathf.SmoothStep(0f, .8f, (height - 3f) / 30f), 90f);
            if (Time.frameCount % 30 == 0) View.Light(Walker.Position);
            // Remembered while walking too, so that even a game that is killed comes back near here.
            if (Time.unscaledTime >= rememberAt)
            {
                rememberAt = Time.unscaledTime + RememberEvery;
                World.Left = Walker.Leaving;
                saveAt = Time.unscaledTime;
            }
            Watch(keys);
        }

        /// <summary>E: in and out of a boat, else what the cabin offers.</summary>
        public void PressE()
        {
            if (Walker == null) return;
            // In bed E sleeps, as the line says, whatever else is within reach.
            if (Adventure != null && !Walker.Abed && Adventure.Press()) return;
            if (Walker.Rowing > 0)
            {
                if (!Walker.Disembark()) Say("row to the shore or the pier to get out", 2.5f);
                saveAt = Time.unscaledTime + SaveAfter;
            }
            else if (!Walker.Looking(out _).HasValue && Walker.BuildingHint == null && Walker.BoatNear() > 0) Walker.Board(Walker.BoatNear());
            else if (Walker.Act() && (Adventure == null || Adventure.MaySleep())) GoToSleep();
        }

        /// <summary>A small soft line about what E would do.</summary>
        private void Hint(float delta)
        {
            Cabin cabin = default;
            Spot? spot = Walker != null && !Moving ? Walker.Looking(out cabin) : null;
            bool abed = Walker != null && Walker.Abed && sleeping < 0f;
            if (abed) hint = "E  sleep until morning";
            if (spot.HasValue)
            {
                CabinState state = life.Of(cabin);
                switch (spot.Value.Use)
                {
                    case Use.Door: hint = state.Door.Wanted ? "E  close the door" : "E  open the door"; break;
                    case Use.Armchair: hint = "E  sit by the fire"; break;
                    case Use.Bed: hint = "E  lie down"; break;
                    case Use.Lamp: hint = state.LampOn[spot.Value.Which] ? "E  lamp off" : "E  lamp on"; break;
                    case Use.Fire: hint = "E  add a log"; break;
                }
            }
            bool boat = false;
            string deed = Walker != null && !Moving && !spot.HasValue && !abed ? Walker.BuildingHint : null;
            if (deed != null) hint = deed;
            if (Walker != null && !Moving && !spot.HasValue && !abed && deed == null)
            {
                if (Walker.Rowing > 0)
                {
                    hint = "W S row  ·  A D turn  ·  E get out";
                    boat = true;
                }
                else if (Walker.BoatNear() > 0)
                {
                    hint = "E  row";
                    boat = true;
                }
            }
            bool there = spot.HasValue || abed || boat || deed != null;
            string offered = Walker != null && !Moving && !abed ? Adventure?.Hint : null;
            if (offered != null)
            {
                hint = offered;
                there = true;
            }
            // Named the first times, then only dotted.
            worded = offered != null || Coach.Near(there ? Coach.Kind(hint) : null);
            offer = offered != null ? Adventure.HintAt : there ? Walker.Offered() : (Vector3?)null;
            use = there && worded ? hint : null;
            hintShown = Mathf.MoveTowards(hintShown, use != null ? 1f : 0f, delta * 3f);
        }

        private void OnGUI()
        {
            long from = Cost.Start();
            DrawAll();
            Cost.Stop("= words and pages (OnGUI)", from);
        }

        private void DrawAll()
        {
            if (Settling && (!Backdrop || PlanningAhead))
            {
                DrawSettling();
                return;
            }
            if (DrawPage()) return;
            if (!Touching)
            {
                DrawButtons();
                DrawSkyButton();
                if (Walker == null && !Moving) toolbar.Draw(Tool);
                ShapingReadout();
            }
            if (Veil > 0f)
            {
                GUI.color = new Color(.02f, .02f, .06f, Veil);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
            DrawDot();
            DrawSky();
            if (!Quiet && !Shutter && Walker != null) Adventure?.Draw();
            if (Touching) return;
            DrawLessons();
            float big = Mathf.Max(16, Screen.height / 40), little = Mathf.Max(11, Screen.height / 80);
            if (!Quiet && !OnlyAdventure && Time.unscaledTime < sayUntil)
                Ui.Name(new Rect(0, Screen.height * .12f, Screen.width, big * 2f), said, big, new Color(Ui.Cream.r, Ui.Cream.g, Ui.Cream.b, Mathf.Clamp01(sayUntil - Time.unscaledTime)));
            if (hintShown > 0f && !Quiet && !OnlyAdventure && hint != null)
            {
                // "E  open the door": the deed is its name, the key stands small under it.
                bool keyed = hint.StartsWith("E  ", System.StringComparison.Ordinal);
                string deed = keyed ? char.ToUpperInvariant(hint[3]) + hint.Substring(4) : hint;
                Ui.Alpha = hintShown;
                Ui.Name(new Rect(0, Screen.height * .76f, Screen.width, big * 1.8f), deed, big * 1.2f, Ui.Cream);
                if (keyed) Ui.Caps(Screen.width / 2f, Screen.height * .76f + big * 1.9f, "Press E", little, Ui.Cream);
                Ui.Alpha = 1f;
            }
            if (!HelpShown || Quiet) return;
            int size = Mathf.Max(11, Screen.height / 76);
            string line = Walker != null
                ? Powers.WalkingHelp(!May(Power.Paint), Visiting ? VisitHelp : null, MapHelp, MuteName, PhotoHelp)
                : "drag paints  ·  [ ] size  ·  , . strength  ·  ; ' cliff height  ·  V kind  ·  right-drag turns  ·  wheel zooms  ·  Q turns a thing  ·  WASD slides  ·  Ctrl+Z / Y  ·  R new seed  ·  "
                    + (World.Left.HasValue ? "Space or Enter steps back in, Shift+Space at the ring" : "Space or Enter steps in") + "  ·  T time  ·  O season  ·  " + MapHelp + (StudioPages.Cards != null && !Visiting ? "G cards  ·  " : "") + MuteName + " mute, - = volume" + PhotoHelp + "  ·  H hide";
            // A narrow window takes more lines: they grow away from the edge.
            float tall = size * 4f;
            bool low = Walker != null;
            var at = new Rect(0, low ? Screen.height - tall - size * .4f : size * .5f, Screen.width, tall);
            Ui.Label(at, line, size, Ui.Cream, low ? TextAnchor.LowerCenter : TextAnchor.UpperCenter);
        }
    }
}
