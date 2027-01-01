using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Wildbrush.Core
{
    /// <summary>
    /// The game's new name moved the folder its saves are in. Where the old one is, and whether to copy from it.
    /// Everything is copied, nothing is moved, deleted or written over.
    /// </summary>
    public static class SaveMove
    {
        public const string OldCompany = "Wildbrush Studio", OldProduct = "Wildbrush", NewName = "Ourwild";
        /// <summary>In the new folder: a copy was begun, and a copy came to its end.</summary>
        public const string Begun = "carry.begun", Done = "carry.done";
        private const string Part = ".carrying";

        public enum Outcome
        {
            /// <summary>Copied over before.</summary>
            Already,
            /// <summary>The new place has saves of its own.</summary>
            HasOwn,
            /// <summary>There is nothing in the old place.</summary>
            Nothing,
            Copied
        }

        /// <summary>A desktop's old folder, "company/product" beside the new one; null when the new one is not ours.</summary>
        public static string DesktopOld(string now)
        {
            var product = new DirectoryInfo(now);
            DirectoryInfo company = product.Parent;
            if (product.Name != NewName || company == null || company.Name != NewName || company.Parent == null) return null;
            return Path.Combine(company.Parent.FullName, OldCompany, OldProduct);
        }

        /// <summary>
        /// A browser keeps the files in /idbfs/(MD5 of the page's folder address). The old folder is the one of the
        /// same page under the old name. Null when the page is not under the new name, or the folder is not named
        /// as expected (then nothing is guessed).
        /// </summary>
        public static string BrowserOld(string now, string page)
        {
            if (string.IsNullOrEmpty(page)) return null;
            int cut = page.IndexOfAny(new[] { '?', '#' });
            if (cut >= 0) page = page.Substring(0, cut);
            int slash = page.LastIndexOf('/');
            if (slash < 0) return null;
            string folder = page.Substring(0, slash);
            now = now.TrimEnd('/');
            int last = now.LastIndexOf('/');
            string name = now.Substring(last + 1);
            foreach (string end in new[] { "", "/" })
            {
                if (Md5(folder + end) != name) continue;
                string marked = folder + "/", old = marked.Replace("/ourwild/", "/wildbrush/");
                if (old == marked) return null;
                return now.Substring(0, last + 1) + Md5(old.Substring(0, old.Length - 1) + end);
            }
            return null;
        }

        public static string Md5(string words)
        {
            using var md5 = MD5.Create();
            var hex = new StringBuilder(32);
            foreach (byte one in md5.ComputeHash(Encoding.UTF8.GetBytes(words))) hex.Append(one.ToString("x2"));
            return hex.ToString();
        }

        /// <summary>
        /// Copies the old folder into the new one, when the new one has no saves of its own. A copy that broke off
        /// is taken up again the next time.
        /// </summary>
        /// <param name="more">There is something to carry that is not in the old folder (Windows' registry).</param>
        /// <param name="rest">What else belongs to the copy; only after it does the copy count as done.</param>
        public static Outcome Carry(string now, string old, bool more = false, Action rest = null)
        {
            if (File.Exists(Path.Combine(now, Done))) return Outcome.Already;
            bool begun = File.Exists(Path.Combine(now, Begun));
            if (!begun && HasSaves(now)) return Outcome.HasOwn;
            var files = new List<string>();
            if (Directory.Exists(old)) List(old, "", files);
            if (files.Count == 0 && !more) return Outcome.Nothing;
            Directory.CreateDirectory(now);
            File.WriteAllText(Path.Combine(now, Begun), old);
            foreach (string file in files)
            {
                string to = Path.Combine(now, file);
                if (File.Exists(to)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                // Under another name until it is whole: half a file must not pass for a save.
                File.Copy(Path.Combine(old, file), to + Part, true);
                File.Move(to + Part, to);
            }
            rest?.Invoke();
            File.WriteAllText(Path.Combine(now, Done), old);
            File.Delete(Path.Combine(now, Begun));
            return Outcome.Copied;
        }

        private static bool HasSaves(string folder)
        {
            if (!Directory.Exists(folder)) return false;
            var files = new List<string>();
            List(folder, "", files);
            // The engine writes its settings by itself; they are no save.
            return files.Exists(f => f != "prefs" && f != "PlayerPrefs" && !f.EndsWith(Part, StringComparison.Ordinal));
        }

        /// <summary>Every file below, but for the engine's logs and its own folder.</summary>
        private static void List(string root, string under, List<string> into)
        {
            string here = under.Length == 0 ? root : Path.Combine(root, under);
            foreach (string file in Directory.GetFiles(here))
            {
                string name = Path.GetFileName(file);
                if (under.Length == 0 && (name == "Player.log" || name == "Player-prev.log" || name == "output_log.txt" ||
                                          name == Begun || name == Done)) continue;
                into.Add(Path.Combine(under, name));
            }
            foreach (string folder in Directory.GetDirectories(here))
            {
                string name = Path.GetFileName(folder);
                if (under.Length == 0 && name == "Unity") continue;
                List(root, Path.Combine(under, name), into);
            }
        }

        /// <summary>The settings the engine keeps for itself are not carried.</summary>
        public static bool Ours(string key) =>
            !key.StartsWith("unity", StringComparison.OrdinalIgnoreCase) && !key.StartsWith("Screenmanager", StringComparison.Ordinal);

        /// <summary>
        /// The keys and values (int, float or string) of a PlayerPrefs file: Linux writes XML, a browser a binary
        /// file that begins "UnityPrf". What cannot be read ends the list.
        /// </summary>
        public static List<KeyValuePair<string, object>> Prefs(byte[] file)
        {
            var all = new List<KeyValuePair<string, object>>();
            if (file.Length >= 16 && Encoding.ASCII.GetString(file, 0, 8) == "UnityPrf") Binary(file, all);
            else Xml(Encoding.UTF8.GetString(file), all);
            return all;
        }

        private static void Binary(byte[] file, List<KeyValuePair<string, object>> into)
        {
            // Two version numbers follow the name. Then: length and key, a kind, the value.
            int at = 16;
            while (at < file.Length)
            {
                int length = file[at++];
                if (at + length >= file.Length) return;
                string key = Encoding.UTF8.GetString(file, at, length);
                at += length;
                int kind = file[at++];
                object value;
                if (kind == 0xFE || kind == 0xFD)
                {
                    if (at + 4 > file.Length) return;
                    if (kind == 0xFE) value = BitConverter.ToInt32(file, at);
                    else value = BitConverter.ToSingle(file, at);
                    at += 4;
                }
                else
                {
                    int size = kind;
                    if (kind == 0x80)
                    {
                        if (at + 4 > file.Length) return;
                        size = BitConverter.ToInt32(file, at);
                        at += 4;
                    }
                    else if (kind > 0x80) return;
                    if (size < 0 || size > file.Length - at) return;
                    value = Encoding.UTF8.GetString(file, at, size);
                    at += size;
                }
                into.Add(new KeyValuePair<string, object>(key, value));
            }
        }

        private static void Xml(string file, List<KeyValuePair<string, object>> into)
        {
            var document = new System.Xml.XmlDocument();
            try
            {
                document.LoadXml(file);
                foreach (System.Xml.XmlElement pref in document.SelectNodes("/unity_prefs/pref"))
                {
                    string key = pref.GetAttribute("name"), words = pref.InnerText.Trim();
                    object value;
                    switch (pref.GetAttribute("type"))
                    {
                        case "int": value = int.Parse(words, CultureInfo.InvariantCulture); break;
                        case "float": value = float.Parse(words, CultureInfo.InvariantCulture); break;
                        case "string": value = Encoding.UTF8.GetString(Convert.FromBase64String(words)); break;
                        default: continue;
                    }
                    into.Add(new KeyValuePair<string, object>(key, value));
                }
            }
            catch (Exception e) when (e is System.Xml.XmlException || e is FormatException || e is OverflowException) { }
        }
    }
}
