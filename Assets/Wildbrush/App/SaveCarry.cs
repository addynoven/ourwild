using System;
using System.IO;
using UnityEngine;
using Wildbrush.Core;

namespace Wildbrush.App
{
    /// <summary>
    /// Brings the saves and settings from the game's old name to the new one, before anything reads them
    /// (Core/SaveMove.cs decides). A phone has none to bring: the new app cannot read the old one's folder.
    /// </summary>
    internal static class SaveCarry
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Carry()
        {
            if (Application.isEditor || Application.platform == RuntimePlatform.Android) return;
            try
            {
                bool browser = Application.platform == RuntimePlatform.WebGLPlayer;
                string now = Application.persistentDataPath;
                string old = browser ? SaveMove.BrowserOld(now, Application.absoluteURL) : SaveMove.DesktopOld(now);
                if (old == null) return;
                bool windows = Application.platform == RuntimePlatform.WindowsPlayer;
                SaveMove.Outcome outcome = SaveMove.Carry(now, old, windows && Registry.HasOld(), () =>
                {
                    if (windows) Registry.Copy();
                    else
                    {
                        Take(Path.Combine(old, "prefs"));
                        Take(Path.Combine(old, "PlayerPrefs"));
                    }
                    PlayerPrefs.Save();
                });
                if (outcome != SaveMove.Outcome.Copied) return;
                Debug.Log("SAVES: copied from the old place");
                Studio.WebPage.Flush();
            }
            catch (Exception e)
            {
                // The game still starts; the copy is taken up again the next time.
                Debug.LogWarning("SAVES: could not copy from the old place: " + e);
            }
        }

        /// <summary>Through PlayerPrefs itself, which may already hold its own file in memory.</summary>
        private static void Take(string file)
        {
            if (!File.Exists(file)) return;
            foreach (var pref in SaveMove.Prefs(File.ReadAllBytes(file)))
            {
                if (!SaveMove.Ours(pref.Key) || PlayerPrefs.HasKey(pref.Key)) continue;
                if (pref.Value is int number) PlayerPrefs.SetInt(pref.Key, number);
                else if (pref.Value is float part) PlayerPrefs.SetFloat(pref.Key, part);
                else PlayerPrefs.SetString(pref.Key, (string)pref.Value);
            }
        }

        /// <summary>
        /// Windows keeps PlayerPrefs in the registry. The values go over byte for byte, whatever their kind, and
        /// none that is there already is written.
        /// </summary>
        private static class Registry
        {
#if UNITY_STANDALONE_WIN
            private static readonly UIntPtr User = new UIntPtr(0x80000001u);
            private const int Read = 0x20019, Write = 0x20006;
            private const string Old = @"Software\" + SaveMove.OldCompany + @"\" + SaveMove.OldProduct;
            private const string Now = @"Software\" + SaveMove.NewName + @"\" + SaveMove.NewName;

            [System.Runtime.InteropServices.DllImport("advapi32", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
            private static extern int RegOpenKeyExW(UIntPtr key, string path, int options, int access, out UIntPtr opened);

            [System.Runtime.InteropServices.DllImport("advapi32", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
            private static extern int RegCreateKeyExW(UIntPtr key, string path, int reserved, string kind, int options, int access,
                IntPtr security, out UIntPtr opened, IntPtr disposition);

            [System.Runtime.InteropServices.DllImport("advapi32", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
            private static extern int RegEnumValueW(UIntPtr key, int index, System.Text.StringBuilder name, ref int nameLength,
                IntPtr reserved, out int type, byte[] data, ref int size);

            [System.Runtime.InteropServices.DllImport("advapi32", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
            private static extern int RegQueryValueExW(UIntPtr key, string name, IntPtr reserved, IntPtr type, IntPtr data, IntPtr size);

            [System.Runtime.InteropServices.DllImport("advapi32", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
            private static extern int RegSetValueExW(UIntPtr key, string name, int reserved, int type, byte[] data, int size);

            [System.Runtime.InteropServices.DllImport("advapi32")]
            private static extern int RegCloseKey(UIntPtr key);

            public static bool HasOld()
            {
                if (RegOpenKeyExW(User, Old, 0, Read, out UIntPtr key) != 0) return false;
                RegCloseKey(key);
                return true;
            }

            public static void Copy()
            {
                if (RegOpenKeyExW(User, Old, 0, Read, out UIntPtr from) != 0) return;
                try
                {
                    int made = RegCreateKeyExW(User, Now, 0, null, 0, Read | Write, IntPtr.Zero, out UIntPtr to, IntPtr.Zero);
                    if (made != 0) throw new IOException("registry: error " + made);
                    try
                    {
                        // 16384 letters and 1 MB are the most a value's name and a PlayerPrefs file hold.
                        var name = new System.Text.StringBuilder(16384);
                        var data = new byte[1 << 20];
                        for (int i = 0; ; i++)
                        {
                            int letters = name.Capacity, size = data.Length;
                            if (RegEnumValueW(from, i, name, ref letters, IntPtr.Zero, out int type, data, ref size) != 0) break;
                            string one = name.ToString();
                            // A value's name is the key with "_h" and a number behind it.
                            if (!SaveMove.Ours(one) || RegQueryValueExW(to, one, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero) == 0) continue;
                            int set = RegSetValueExW(to, one, 0, type, data, size);
                            if (set != 0) throw new IOException("registry: error " + set);
                        }
                    }
                    finally { RegCloseKey(to); }
                }
                finally { RegCloseKey(from); }
            }
#else
            public static bool HasOld() => false;
            public static void Copy() { }
#endif
        }
    }
}
