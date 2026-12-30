// What the web page does around the game, done by the app: worlds and brushes by link (the same server
// with the same limits), the phone's share sheet, photos to the gallery, worlds as files, the terms one
// accepts before sharing, reporting, and hiding a maker.
#if !UNITY_WEBGL || UNITY_EDITOR
// The app only: in a browser the page does this.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    public sealed class AppSharing : MonoBehaviour
    {
        private const string Server = "https://wildbrush-share.wildbrush-share.workers.dev";
        private const string Web = "https://addynoven.github.io/wildbrush/play/";
        private const string TermsKey = "share.terms", SharesKey = "share.mine", HiddenKey = "share.hidden", MakerKey = "share.maker";
        private static readonly Regex Link = new Regex(@"(?:wildbrush://|[?&])(w|b)[=/]([0-9A-Za-z]{10})(?![0-9A-Za-z])");

        private enum Box { None, Terms, Share, Open, Report }

        [Serializable] private sealed class Shared { public string id, key, name; }
        [Serializable] private sealed class Mine { public List<Shared> all = new List<Shared>(); }
        [Serializable] private sealed class Hidden { public List<string> makers = new List<string>(), worlds = new List<string>(); }
        [Serializable] private sealed class Answer { public string id, key, name, maker, recipe, error; public int rev; }

        private StudioScreen studio;
        private Camera view;
        private Box box;
        private string line = "", worldName = "", maker = "", typed = "", visitedId, visitedMaker = "", link;
        private bool busy, taking;
        private GUIStyle button, field;

        public TouchOverlay Overlay { get; set; }
        public bool Open => box != Box.None;
        private static string Passing => Path.Combine(Application.temporaryCachePath, "passing.wild");

        public static AppSharing Make(StudioScreen studio, Camera view)
        {
            var sharing = new GameObject("AppSharing").AddComponent<AppSharing>();
            sharing.studio = studio;
            sharing.view = view;
            sharing.maker = PlayerPrefs.GetString(MakerKey, "");
            BrushShare.InApp = sharing;
            Application.deepLinkActivated += sharing.Follow;
            if (!string.IsNullOrEmpty(Application.absoluteURL)) sharing.Follow(Application.absoluteURL);
            return sharing;
        }

        private void OnDestroy() => Application.deepLinkActivated -= Follow;

        /// <summary>A link from outside, or one the player pasted.</summary>
        public void Follow(string address)
        {
            Match found = Link.Match(address ?? "");
            if (!found.Success)
            {
                Show(Box.Open, "That is not a Wildbrush link.");
                return;
            }
            if (found.Groups[1].Value == "w") StartCoroutine(Visit(found.Groups[2].Value));
            else StartCoroutine(Brush(found.Groups[2].Value));
        }

        private void Show(Box next, string words = "")
        {
            box = next;
            line = words;
        }

        /// <summary>True if the back button was used up here.</summary>
        public bool Back()
        {
            if (box == Box.None) return false;
            box = Box.None;
            return true;
        }

        public void ShowShare() => Show(PlayerPrefs.GetInt(TermsKey, 0) == 1 ? Box.Share : Box.Terms);
        public void ShowOpen() => Show(Box.Open);

        public void VisitEntries(Action<string, Action> entry)
        {
            entry("Make it mine", () =>
            {
                studio.KeepVisit();
                visitedId = null;
            });
            entry("Back to my world", () =>
            {
                studio.EndVisit();
                visitedId = null;
            });
            if (visitedId == null) return;
            entry("Report", () => Show(Box.Report, "Report this world as something that should not be shared?"));
            entry(visitedMaker.Length > 0 ? "Hide this maker" : "Hide this world", () =>
            {
                Hidden hidden = Read<Hidden>(HiddenKey);
                if (visitedMaker.Length > 0) hidden.makers.Add(visitedMaker);
                else hidden.worlds.Add(visitedId);
                Write(HiddenKey, hidden);
                studio.EndVisit();
                visitedId = null;
                Show(Box.Open, "Hidden. You will not be shown it again.");
            });
        }

        public void Photo()
        {
            if (!taking && !studio.PageOpen) StartCoroutine(TakePhoto());
        }

        private IEnumerator TakePhoto()
        {
            taking = true;
            byte[] png = null;
            // Two frames: the menu is gone before the picture is taken.
            yield return null;
            yield return PhotoTaker.Take(view, studio, p => png = p);
            string name = "wildbrush-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".png";
            studio.Say(Phone.SavePicture(png, name) ? "photo saved to your gallery" : "the photo could not be saved", 3f);
            taking = false;
        }

        private static T Read<T>(string key) where T : new()
        {
            string json = PlayerPrefs.GetString(key, "");
            return json.Length > 0 ? JsonUtility.FromJson<T>(json) : new T();
        }

        private static void Write<T>(string key, T value)
        {
            PlayerPrefs.SetString(key, JsonUtility.ToJson(value));
            PlayerPrefs.Save();
        }

        private static string Said(string code)
        {
            switch (code)
            {
                case "unknown": return "This isn't here. It may have been deleted, or the link is not whole.";
                case "hidden": return "This is hidden while someone takes a look at it.";
                case "newer": return "This was made with a newer Wildbrush. Update the app.";
                case "too-big": return "This world is too big to share.";
                case "too-many": return "That is a lot of sharing. Please wait a while and try again.";
                case "busy": return "The sharing server has had enough for today. Please try again tomorrow.";
                case "broken": return "The file is damaged, so it cannot be opened or shared.";
                case "network": return "No connection to the sharing server. Your world is safe here.";
                default: return "Something went wrong. Please try again in a little while.";
            }
        }

        /// <summary>One call to the server. done gets the answer's bytes, or null and why.</summary>
        private IEnumerator Ask(string method, string path, byte[] body, string key, Action<byte[], string> done)
        {
            busy = true;
            using (var request = new UnityWebRequest(Server + path, method))
            {
                request.timeout = 20;
                request.downloadHandler = new DownloadHandlerBuffer();
                if (body != null) request.uploadHandler = new UploadHandlerRaw(body) { contentType = "application/octet-stream" };
                if (key != null) request.SetRequestHeader("Authorization", "Bearer " + key);
                yield return request.SendWebRequest();
                busy = false;
                if (request.result == UnityWebRequest.Result.Success) done(request.downloadHandler.data ?? new byte[0], null);
                else if (request.result != UnityWebRequest.Result.ProtocolError) done(null, "network");
                else
                {
                    Answer refused = null;
                    try { refused = JsonUtility.FromJson<Answer>(request.downloadHandler.text); }
                    catch (ArgumentException) { }
                    done(null, refused?.error ?? (request.responseCode == 429 ? "too-many" : "busy"));
                }
            }
        }

        private static Answer Parse(byte[] bytes) => JsonUtility.FromJson<Answer>(System.Text.Encoding.UTF8.GetString(bytes));

        private IEnumerator Visit(string id)
        {
            Show(Box.Open, "Fetching the world...");
            Hidden hidden = Read<Hidden>(HiddenKey);
            Answer about = null;
            byte[] file = null;
            string why = null;
            yield return Ask("GET", "/api/worlds/" + id, null, null, (bytes, error) =>
            {
                why = error;
                if (bytes != null) about = Parse(bytes);
            });
            if (about != null && (hidden.worlds.Contains(id) || (!string.IsNullOrEmpty(about.maker) && hidden.makers.Contains(about.maker))))
            {
                Show(Box.Open, "You have hidden this.");
                yield break;
            }
            if (about != null)
                yield return Ask("GET", "/api/worlds/" + id + "/file?rev=" + about.rev, null, null, (bytes, error) =>
                {
                    why = error;
                    file = bytes;
                });
            if (file == null)
            {
                Show(Box.Open, Said(why));
                yield break;
            }
            File.WriteAllBytes(Passing, file);
            WorldFile.Verdict verdict = WorldFile.Check(Passing);
            if (verdict != WorldFile.Verdict.Ok)
            {
                Show(Box.Open, Said(verdict == WorldFile.Verdict.Newer ? "newer" : "broken"));
                yield break;
            }
            studio.BeginVisit(WorldStore.Load(Passing));
            visitedId = id;
            visitedMaker = about.maker ?? "";
            Show(Box.None);
            studio.Say((string.IsNullOrEmpty(about.name) ? "a painted world" : about.name) +
                       (visitedMaker.Length > 0 ? " by " + visitedMaker : ""), 6f);
        }

        private IEnumerator Brush(string id)
        {
            yield return Ask("GET", "/api/brushes/" + id, null, null, (bytes, error) =>
            {
                if (bytes == null) Show(Box.Open, Said(error));
                else BrushShare.Arrive(Parse(bytes).recipe);
            });
        }

        public void ShareBrush(BrushRecipe recipe)
        {
            if (PlayerPrefs.GetInt(TermsKey, 0) != 1)
            {
                Show(Box.Terms);
                return;
            }
            StartCoroutine(Ask("POST", "/api/brushes", System.Text.Encoding.UTF8.GetBytes(BrushFile.Write(recipe)), null, (bytes, error) =>
            {
                if (bytes == null) studio.Say(Said(error), 4f);
                else Phone.Share("A Wildbrush brush: " + Web + "?b=" + Parse(bytes).id + "\nIn the app: wildbrush://b/" + Parse(bytes).id);
            }));
        }

        private void ShareWorld(Shared old)
        {
            PlayerPrefs.SetString(MakerKey, maker.Trim());
            WorldStore.Save(studio.Seen(), Passing);
            string query = "?name=" + UnityWebRequest.EscapeURL(worldName.Trim()) + "&maker=" + UnityWebRequest.EscapeURL(maker.Trim()) + "&first=";
            line = "Sending your world...";
            StartCoroutine(Ask(old == null ? "POST" : "PUT", "/api/worlds" + (old == null ? "" : "/" + old.id) + query,
                File.ReadAllBytes(Passing), old?.key, (bytes, error) =>
                {
                    if (bytes == null)
                    {
                        line = Said(error);
                        return;
                    }
                    Mine mine = Read<Mine>(SharesKey);
                    Shared entry = old;
                    if (entry == null)
                    {
                        Answer made = Parse(bytes);
                        entry = new Shared { id = made.id, key = made.key };
                    }
                    entry.name = worldName.Trim();
                    mine.all.RemoveAll(s => s.id == entry.id);
                    mine.all.Insert(0, entry);
                    Write(SharesKey, mine);
                    line = "Your world has a link.";
                    Send(entry.id);
                }));
        }

        private void Send(string id)
        {
            link = Web + "?w=" + id;
            Phone.Share("Walk through my world: " + link + "\nIn the app: wildbrush://w/" + id);
        }

        private void Drop(Shared shared)
        {
            StartCoroutine(Ask("DELETE", "/api/worlds/" + shared.id, null, shared.key, (bytes, error) =>
            {
                if (bytes == null && error != "unknown")
                {
                    line = Said(error);
                    return;
                }
                Mine mine = Read<Mine>(SharesKey);
                mine.all.RemoveAll(s => s.id == shared.id);
                Write(SharesKey, mine);
                line = "Deleted.";
            }));
        }

        private void SaveFile()
        {
            WorldStore.Save(studio.Seen(), Passing);
            line = Phone.SaveDownload(File.ReadAllBytes(Passing), "wildbrush-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".wild")
                ? "Saved to your Downloads." : "It could not be saved.";
        }

        /// <summary>From the file picker (Wild.java): the path of a copy of the chosen file, or nothing.</summary>
        public void Picked(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            if (studio.OpenFile(path)) Show(Box.None);
            else Show(Box.Open, Said("broken"));
        }

        // ---- the boxes, in points (see TouchOverlay) ----

        public void Draw(float point, Rect safe, GUIStyle words)
        {
            if (box == Box.None) return;
            if (button == null)
            {
                button = new GUIStyle(GUI.skin.button) { font = words.font, fontSize = 15, wordWrap = true };
                field = new GUIStyle(GUI.skin.textField) { fontSize = 17, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(8, 8, 0, 0) };
            }
            float wide = Mathf.Min(560f, safe.width - 24f), high = Mathf.Min(320f, safe.height - 16f);
            var on = new Rect(safe.center.x - wide / 2f, safe.y + 8f, wide, high);
            GUI.color = new Color32(43, 26, 38, 248);
            GUI.DrawTexture(on, Texture2D.whiteTexture);
            GUI.color = Color.white;
            words.fontSize = 15;
            words.normal.textColor = new Color32(246, 236, 214, 255);
            float x = on.x + 14f, y = on.y + 10f, inner = wide - 28f;
            bool Press(float px, float py, float w, string what) => GUI.Button(new Rect(px, py, w, 48f), what, button) && !busy;
            void Say(string what, float tall)
            {
                GUI.Label(new Rect(x, y, inner, tall), what, words);
                y += tall + 4f;
            }

            if (box == Box.Terms)
            {
                Say("Before you share", 28f);
                Say("A shared world or brush can be seen by anyone with its link, with the names you give it. Share only what is " +
                    "yours to share. No hateful, sexual, violent or illegal words. Others can report it, and reported things are " +
                    "hidden and may be removed. You can delete what you shared.", 130f);
                if (Press(x, on.yMax - 58f, inner / 2f - 4f, "I accept"))
                {
                    PlayerPrefs.SetInt(TermsKey, 1);
                    PlayerPrefs.Save();
                    Show(Box.Share);
                }
                if (Press(x + inner / 2f + 4f, on.yMax - 58f, inner / 2f - 4f, "Not now")) Show(Box.None);
                return;
            }
            if (box == Box.Report)
            {
                Say(line, 60f);
                if (Press(x, on.yMax - 58f, inner / 2f - 4f, "Report") && visitedId != null)
                    StartCoroutine(Ask("POST", "/api/worlds/" + visitedId + "/report", new byte[0], null, (bytes, error) =>
                    {
                        Show(Box.None);
                        studio.Say(bytes != null ? "reported, thank you" : Said(error), 4f);
                    }));
                if (Press(x + inner / 2f + 4f, on.yMax - 58f, inner / 2f - 4f, "Cancel")) Show(Box.None);
                return;
            }
            if (box == Box.Share)
            {
                Say("Share your world", 24f);
                GUI.Label(new Rect(x, y, 110f, 44f), "World's name", words);
                worldName = GUI.TextField(new Rect(x + 116f, y, inner - 116f, 44f), worldName, 40, field);
                y += 50f;
                GUI.Label(new Rect(x, y, 110f, 44f), "Your name", words);
                maker = GUI.TextField(new Rect(x + 116f, y, inner - 116f, 44f), maker, 40, field);
                y += 50f;
                Mine mine = Read<Mine>(SharesKey);
                float third = (inner - 12f) / 3f;
                if (Press(x, y, third, "Share")) ShareWorld(null);
                if (Press(x + third + 6f, y, third, "Save as file")) SaveFile();
                if (studio.HasOldWorld && Press(x + 2f * (third + 6f), y, third, "My old world"))
                {
                    studio.BringOldBack();
                    Show(Box.None);
                }
                y += 52f;
                if (mine.all.Count > 0)
                {
                    // The last one shared; updating keeps its link.
                    Shared last = mine.all[0];
                    if (Press(x, y, third, "Link again")) Send(last.id);
                    if (Press(x + third + 6f, y, third, "Update it")) ShareWorld(last);
                    if (Press(x + 2f * (third + 6f), y, third, "Delete it")) Drop(last);
                }
            }
            else
            {
                Say("Open a friend's world", 24f);
                typed = GUI.TextField(new Rect(x, y, inner - 196f, 48f), typed, 120, field);
                if (Press(x + inner - 190f, y, 90f, "Paste")) typed = GUIUtility.systemCopyBuffer ?? "";
                if (Press(x + inner - 94f, y, 94f, "Open")) Follow(typed);
                y += 58f;
                float half = inner / 2f - 4f;
                if (Press(x, y, half, "Open a world file"))
                {
                    if (studio.HasOwnWorld) line = "Your world now is kept as \"My old world\".";
                    Phone.Pick("AppSharing");
                }
                Hidden hidden = Read<Hidden>(HiddenKey);
                if (hidden.makers.Count + hidden.worlds.Count > 0 && Press(x + half + 8f, y, half, "Show hidden again"))
                {
                    Write(HiddenKey, new Hidden());
                    line = "Nothing is hidden now.";
                }
                y += 56f;
            }
            GUI.Label(new Rect(x, on.yMax - 108f, inner, 48f), line, words);
            if (Press(x + inner - 110f, on.yMax - 56f, 110f, "Close")) Show(Box.None);
        }
    }
}
#endif
