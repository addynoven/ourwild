using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using Wildbrush.Scenery;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    public enum ValleyPhase
    {
        None,
        /// <summary>The adventure being played is on its way to becoming a valley.</summary>
        Sharing,
        /// <summary>Asking to be let in.</summary>
        Entering,
        /// <summary>The land and the state are coming; <see cref="Valley.Part"/> says how far.</summary>
        Loading,
        Playing,
        /// <summary>No line: one plays on, and what one does is sent when the line is back.</summary>
        Lost,
        /// <summary>Refused or ended; <see cref="Valley.Why"/>.</summary>
        Over,
    }

    /// <summary>A valley this computer has been in.</summary>
    public sealed class Known
    {
        public string Code, Title;
        /// <summary>Unix seconds.</summary>
        public long Played;
        public string[] Names;
    }

    /// <summary>What the server says about a valley. <see cref="Names"/> and <see cref="Here"/> go by slot.</summary>
    public sealed class Seen
    {
        public string Title;
        public string[] Names;
        public bool[] Here;
        /// <summary>Unix seconds.</summary>
        public long Played;
    }

    /// <summary>The shared valley as the pages use it (docs/adventure-valley.md, section 4).</summary>
    public static class Valley
    {
        private const string KeyPref = "together.key";

        private static ValleyFiles files;
        private static List<Known> all;
        private static float allRead;
        private static readonly ValleyAsking asking = new ValleyAsking();
        private static readonly List<Func<bool>> waiting = new List<Func<bool>>();
        private static GameObject pump;
        private static StudioScreen screen;
        private static Kit looks;
        private static bool sharing, inside;
        private static string code = "", why = "";
        private static int tried;

        internal static TogetherSession Session { get; private set; }
        /// <summary>A session in memory for the film (AdCast).</summary>
        internal static void Stage(TogetherSession session) => Session = session;

        /// <summary>The session whose world is being begun just now.</summary>
        internal static TogetherSession Loading { get; private set; }
        /// <summary>One who was left and still has something to send.</summary>
        private static TogetherSession leaving;

        private static ValleyFiles Files => files ??= new ValleyFiles(Path.Combine(Application.persistentDataPath, "valleys"));

        /// <summary>The valleys on this computer, last played first.</summary>
        public static IReadOnlyList<Known> All
        {
            get
            {
                // A page asks in every frame.
                if (all == null || Time.realtimeSinceStartup - allRead > 1f)
                {
                    all = Files.All();
                    allRead = Time.realtimeSinceStartup;
                }
                return all;
            }
        }

        public static ValleyPhase Phase
        {
            get
            {
                if (sharing) return ValleyPhase.Sharing;
                if (Session == null) return why.Length > 0 ? ValleyPhase.Over : ValleyPhase.None;
                if (Session.Phase == TogetherPhase.Over) return ValleyPhase.Over;
                if (Session.Phase == TogetherPhase.Connecting) return ValleyPhase.Entering;
                if (Session.Phase == TogetherPhase.Loading) return ValleyPhase.Loading;
                return Session.Offline ? ValleyPhase.Lost : ValleyPhase.Playing;
            }
        }

        /// <summary>Eight letters without a dash, or "".</summary>
        public static string Code => code;
        /// <summary>Why it is over: the server's word ("code", "full", "version" ...), a whole sentence, or "".</summary>
        public static string Why => Session?.Why ?? why;
        /// <summary>How much has come or gone while loading or sharing, 0 to 1.</summary>
        public static float Part => Session?.Come ?? 0f;

        /// <summary>
        /// The adventure just set out for becomes a valley. Entered under the bar it begins over several frames, and
        /// until then there is no part to share it with: that is waited for.
        /// </summary>
        public static void ShareOnceIn(StudioScreen studio, string name, string title)
        {
            Leave();
            Pumping();
            sharing = true;
            int mine = ++tried;
            waiting.Add(() =>
            {
                if (mine != tried) return true;
                if (studio.Settling) return false;
                sharing = false;
                if (AdventurePlay.Current?.Get<Together>() != null) Share(name, title);
                else Failed("The adventure could not be opened.");
                return true;
            });
        }

        /// <summary>In <see cref="AdventureState.Numbers"/>: which adventure this is, so that it keeps its valley.</summary>
        private const string Which = "valley.id";

        /// <summary>The adventure now being played becomes a valley, or goes back into the one made from it.</summary>
        public static void Share(string name, string title)
        {
            AdventurePlay play = AdventurePlay.Current;
            Together part = play?.Get<Together>();
            if (part == null || sharing) return;
            Leave();
            Pumping();
            sharing = true;
            why = "";
            int mine = ++tried;
            name = Named(name);
            title = (title ?? "").Trim();
            var store = new WebStore(Web(), Key());
            if (play.State.Number(Which) <= 0)
            {
                // Small enough for a double to hold it exactly.
                play.State.Numbers[Which] = 1 + (BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0) >> 14);
                play.Studio.PageHidden(); // which saves the adventure
            }
            string from = "together.from." + play.State.Number(Which).ToString("F0", System.Globalization.CultureInfo.InvariantCulture);
            new ValleyShare
            {
                Ask = (method, path, body, then) => Then(store.Ask(method, path, body), then),
                Recall = () => PlayerPrefs.GetString(from, ""),
                Remember = words =>
                {
                    PlayerPrefs.SetString(from, words);
                    PlayerPrefs.Save();
                },
                Land = () =>
                {
                    try { return Land(play.World); }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                    {
                        Debug.LogWarning("could not pack the land: " + e.Message);
                        return null;
                    }
                },
                Wanted = () =>
                {
                    if (mine != tried) return false;
                    if (AdventurePlay.Current == play) return true;
                    Failed(ValleyShare.NotReached);
                    return false;
                },
                Done = (end, said, land) =>
                {
                    sharing = false;
                    if (end == ShareEnd.Failed) why = said;
                    else if (end == ShareEnd.GoBack) GoBack(play, said, name);
                    else
                    {
                        code = said;
                        Files.PutLand(code, land);
                        Files.Keep(new Known { Code = code, Title = title, Played = Now(), Names = new[] { name } });
                        all = null;
                        // From here on the game keeps this world in the valley's folder, never over the own adventure.
                        play.Studio.KeepAdventureIn(Path.Combine(Files.Folder(code), "playing.wild"));
                        play.Me.Name = name;
                        screen = play.Studio;
                        looks = play.Kit;
                        Session = TogetherSession.Share(NewWire(), Line(code), store, Files, code, name, Key(), play.State);
                        Session.Person = Together.PlayerPerson;
                        inside = true;
                        part.Bind(Session);
                    }
                },
            }.Run(name, title);
        }

        /// <summary>
        /// Into the valley made from this adventure before. The adventure is saved and left as it is, and the sheet
        /// with the code stands there again once the valley does.
        /// </summary>
        private static void GoBack(AdventurePlay play, string valley, string name)
        {
            StudioScreen studio = play.Studio;
            Enter(studio, play.Kit, valley, name);
            TogetherSession entered = Session;
            waiting.Add(() =>
            {
                if (Session != entered || entered == null || entered.Phase == TogetherPhase.Over) return true;
                if (!inside || studio.Settling) return false;
                studio.Show(() => new MenuPage(true));
                return true;
            });
        }

        public static void Enter(StudioScreen studio, Kit kit, string code, string name)
        {
            Leave();
            Pumping();
            screen = studio;
            looks = kit;
            why = "";
            inside = false;
            Valley.code = Clean(code);
            if (Valley.code.Length != 8)
            {
                why = "code";
                return;
            }
            var store = new WebStore(Web(), Key());
            Session = TogetherSession.Enter(NewWire(), Line(Valley.code), store, Files, Valley.code, Named(name), Key());
            Session.Person = Together.PlayerPerson;
            string entered = Valley.code;
            Ask(entered, seen =>
            {
                if (seen == null || Session == null || Valley.code != entered) return;
                Files.Keep(new Known { Code = entered, Title = seen.Title, Played = Now(), Names = seen.Names });
                all = null;
            });
        }

        /// <summary>For the trial: how long nobody had played, in seconds, when the valley was last loaded.</summary>
        internal static int Away { get; private set; }

        /// <summary>Saves, then goes.</summary>
        public static void Leave()
        {
            tried++;
            sharing = false;
            inside = false;
            why = "";
            code = "";
            TogetherSession old = Session;
            Session = null;
            if (old == null) return;
            old.Leave();
            if (old.Phase == TogetherPhase.Over) return;
            leaving?.Dispose();
            leaving = old;
        }

        internal static void Quit()
        {
            Leave();
            leaving?.Dispose();
            leaving = null;
        }

        /// <summary>Only from this computer's list.</summary>
        public static void Forget(string code)
        {
            Files.Forget(Clean(code));
            all = null;
        }

        /// <summary>Title, names, who is in now; null when not reachable.</summary>
        public static void Ask(string code, Action<Seen> then)
        {
            Pumping();
            string asked = Clean(code);
            Seen seen = null;
            asking.Add(asked, done => Then(new WebStore(Web(), Key()).Ask("GET", "/valley/" + asked, null), answer =>
            {
                if (answer.Status == 200 && answer.Body != null && WireText.Read(Encoding.UTF8.GetString(answer.Body)) is Dictionary<string, object> said)
                {
                    seen = new Seen { Title = WireText.Text(said, "title") ?? "", Played = WireText.Number(said, "played", 0) };
                    var names = new List<string>();
                    if (said.TryGetValue("names", out object n) && n is List<object> list)
                        foreach (object one in list) names.Add(one as string ?? "");
                    var here = new bool[names.Count];
                    if (said.TryGetValue("here", out object h) && h is List<object> flags)
                        for (int i = 0; i < flags.Count && i < here.Length; i++)
                            here[i] = flags[i] is true;
                    seen.Names = names.ToArray();
                    seen.Here = here;
                }
                // Gone from the server: off the list, so that it is not asked again. Files on disk stay.
                else if (ValleyAsking.Gone(answer.Status, answer.Body) && asked != Code) Forget(asked);
                done();
            }), () => then?.Invoke(seen));
        }

        internal static void Pump(float step)
        {
            for (int i = waiting.Count - 1; i >= 0; i--)
                if (i < waiting.Count && waiting[i]())
                    waiting.RemoveAt(i);
            if (leaving != null)
            {
                leaving.Update(step);
                if (leaving.Phase == TogetherPhase.Over) leaving = null;
            }
            TogetherSession session = Session;
            if (session == null) return;
            session.Update(step);
            if (session != Session) return;
            // Ended while one walks in it: the pages see that and go back to the title (ValleyWatch).
            // Also a second time: the session gives up a valley that others have played on, to load it anew.
            if (session.World != null && Loading == null) Load(session);
        }

        private static TogetherSession plannedFor;

        /// <summary>A valley is begun from a file of its own, never over an adventure that is one's own.</summary>
        private static void Load(TogetherSession session)
        {
            if (screen.PlanningAhead) return;
            ValleyWorld came = session.World;
            Loading = session;
            try
            {
                if (inside && screen.Adventure != null)
                {
                    // Ended before the file is written over, and without a picture of it.
                    bool quiet = screen.Quiet;
                    screen.Quiet = true;
                    screen.EndAdventure();
                    screen.Quiet = quiet;
                    inside = false;
                }
                string path = Path.Combine(Files.Folder(session.Code), "playing.wild");
                Files.Put(path, came.Land);
                // A 4 km land is planned first, under the bar; this is come to again each frame until it is.
                // Once for each session: a plan that failed is left to Load, which says so.
                if (plannedFor != session && WorldStore.PlanSeed(path) is int seed && !BigMaker.Planned(seed))
                {
                    plannedFor = session;
                    screen.PlanAhead(BigMaker.Planning(seed));
                    return;
                }
                WorldData world = WorldStore.Load(path) ?? throw new FileNotFoundException(path);
                world.ForgetBlocks();
                string look = world.Look;
                foreach (KeyValuePair<string, byte[]> block in came.Save.Blocks) world.Blocks[block.Key] = block.Value;
                // The look came with the land and stays, whatever a save says.
                world.Look = look;
                ValleyMap.Read(world, came.Save.Map);
                world.Hour = came.Save.Hour;
                WorldStore.Save(world, path);
                AdventurePlay play = AdventurePlay.Continue(screen, looks, path);
                // Nobody took it (the part is left out): do not load it again in every frame.
                if (session.World != null)
                {
                    NotOpened();
                    return;
                }
                inside = true;
                Away = came.Away;
                if (came.Away > 0)
                {
                    play.PassAway(came.Away);
                    session.SaveSoon();
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("could not go into the valley: " + e.Message);
                NotOpened();
            }
            finally { Loading = null; }
        }

        private static void NotOpened()
        {
            Leave();
            why = "The valley could not be opened.";
            if (screen != null && screen.Adventure != null) ValleyWatch.ToStart(screen, why);
        }

        /// <summary>The land alone: the world without anything that changes.</summary>
        private static byte[] Land(WorldData now)
        {
            WorldData land = now.Beside();
            land.ForgetBlocks();
            land.Left = null;
            string path = Path.Combine(Application.temporaryCachePath, "valley-land.wild");
            WorldStore.Save(land, path);
            byte[] bytes = File.ReadAllBytes(path);
            File.Delete(path);
            return bytes;
        }

        private static void Failed(string word)
        {
            sharing = false;
            why = word;
        }

        private static void Then(Task<StoreAnswer> task, Action<StoreAnswer> act) => waiting.Add(() =>
        {
            if (!task.IsCompleted) return false;
            act(task.Status == TaskStatus.RanToCompletion ? task.Result : default);
            return true;
        });

        private static long Now() => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        /// <summary>As typed or pasted: capital letters, no dash, no spaces.</summary>
        internal static string Clean(string typed)
        {
            var kept = new StringBuilder(8);
            foreach (char c in typed ?? "")
                if (TogetherPageRules.Letters.IndexOf(char.ToUpperInvariant(c)) >= 0)
                    kept.Append(char.ToUpperInvariant(c));
            return kept.ToString();
        }

        private static string Named(string name)
        {
            name = TogetherPageRules.Name(name);
            return name.Length > 0 ? name : "Somebody";
        }

        /// <summary>The server without its path: <c>ws://host:port</c>.</summary>
        private static string Base()
        {
            var at = new Uri(Together.Server);
            return at.Scheme + "://" + at.Authority;
        }

        private static string Line(string code) => Base() + "/valley/" + code + "/play";

        private static string Web() => "http" + Base().Substring(2);

        private static IWire NewWire()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            IWire server = new BrowserWire();
#else
            IWire server = new SocketWire();
#endif
            return Direct.Make != null && PlayerPrefs.GetInt("Direct", 1) != 0 ? new DirectWire(server) : server;
        }

        /// <summary>Who comes back: made once and kept.</summary>
        private static string Key()
        {
            string key = PlayerPrefs.GetString(KeyPref, "");
            if (key.Length == 32) return key;
            key = Guid.NewGuid().ToString("N");
            PlayerPrefs.SetString(KeyPref, key);
            PlayerPrefs.Save();
            return key;
        }

        private static void Pumping()
        {
            if (pump != null) return;
            pump = new GameObject("Together");
            UnityEngine.Object.DontDestroyOnLoad(pump);
            pump.AddComponent<TogetherPump>();
        }

        private sealed class WebStore : IStore
        {
            private readonly string server, key;

            public WebStore(string server, string key)
            {
                this.server = server;
                this.key = key;
            }

            public Task<StoreAnswer> Ask(string method, string path, byte[] body)
            {
                var done = new TaskCompletionSource<StoreAnswer>();
                var request = new UnityWebRequest(server + path, method) { downloadHandler = new DownloadHandlerBuffer(), timeout = 60 };
                if (body != null) request.uploadHandler = new UploadHandlerRaw(body) { contentType = "application/octet-stream" };
                request.SetRequestHeader("Authorization", "Bearer " + key);
                request.SendWebRequest().completed += _ =>
                {
                    done.TrySetResult(new StoreAnswer { Status = (int)request.responseCode, Body = request.downloadHandler.data });
                    request.Dispose();
                };
                return done.Task;
            }
        }
    }

    /// <summary>The names and places written on the map, as a save carries them.</summary>
    internal static class ValleyMap
    {
        public static byte[] Write(WorldData world)
        {
            var bytes = new MemoryStream();
            using (var to = new BinaryWriter(bytes))
            {
                to.Write(world.Names.Count);
                foreach (PlaceName name in world.Names)
                {
                    to.Write((byte)name.Kind);
                    to.Write(name.X);
                    to.Write(name.Z);
                    to.Write(name.Text ?? "");
                    to.Write(name.Own);
                }
                to.Write(world.Spots.Count);
                foreach (MapPlace spot in world.Spots)
                {
                    to.Write((byte)spot.Type);
                    to.Write(spot.X);
                    to.Write(spot.Z);
                    to.Write(spot.Yaw);
                    to.Write(spot.Radius);
                    to.Write(spot.Look);
                }
            }
            return bytes.ToArray();
        }

        /// <summary>Broken or empty bytes leave the map as it was.</summary>
        public static void Read(WorldData world, byte[] map)
        {
            try
            {
                var from = new BinaryReader(new MemoryStream(map ?? new byte[0]));
                var names = new List<PlaceName>();
                for (int i = from.ReadInt32(); i > 0 && names.Count < WorldData.MostNames; i--)
                    names.Add(new PlaceName { Kind = (PlaceKind)from.ReadByte(), X = from.ReadSingle(), Z = from.ReadSingle(), Text = from.ReadString(), Own = from.ReadBoolean() });
                var spots = new List<MapPlace>();
                for (int i = from.ReadInt32(); i > 0 && spots.Count < Spots.Most; i--)
                    spots.Add(new MapPlace { Type = (PlaceType)from.ReadByte(), X = from.ReadSingle(), Z = from.ReadSingle(), Yaw = from.ReadSingle(), Radius = from.ReadSingle(), Look = from.ReadInt32() });
                world.Names.Clear();
                world.Names.AddRange(names);
                world.Spots.Clear();
                world.Spots.AddRange(spots);
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is FormatException)
            {
                Debug.LogWarning("the names on the map could not be read: " + e.Message);
            }
        }
    }
}
