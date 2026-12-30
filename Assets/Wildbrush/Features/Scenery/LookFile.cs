using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// <c>look.json</c> beside the game (next to the program, not in its data folder): when it is there, the
    /// look on foot is read from it, and read again whenever it is saved, so a look is tuned while the game runs.
    /// </summary>
    public static class LookFile
    {
        private static DateTime read;
        private static float next;

        /// <summary>Where the file is looked for; null where a game has no folder of its own (the web).</summary>
        public static string Path
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return null;
#else
                string data = Application.dataPath;
                string folder = string.IsNullOrEmpty(data) ? null : System.IO.Path.GetDirectoryName(data);
                return string.IsNullOrEmpty(folder) ? null : System.IO.Path.Combine(folder, "look.json");
#endif
            }
        }

        /// <summary>Read the file now, if there is one.</summary>
        public static void Load()
        {
            read = default;
            // -writelook: put the look that is built in beside the game, to begin a new one from.
            string path = Path;
            if (path != null && Array.IndexOf(Environment.GetCommandLineArgs(), "-writelook") >= 0 && !File.Exists(path))
            {
                try
                {
                    File.WriteAllText(path, new Look().ToJson());
                }
                catch (IOException error)
                {
                    Debug.LogWarning("look.json: " + error.Message);
                }
                catch (UnauthorizedAccessException error)
                {
                    Debug.LogWarning("look.json: " + error.Message);
                }
            }
            Check();
        }

        /// <summary>Once a second: has the file been saved again?</summary>
        public static void Tick()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;
            Check();
        }

        private static void Check()
        {
            string path = Path;
            if (path == null) return;
            try
            {
                if (!File.Exists(path))
                {
                    // Taken away again: back to the look that is built in.
                    if (read != default)
                    {
                        read = default;
                        Atmosphere.Use(new Look());
                    }
                    return;
                }
                DateTime saved = File.GetLastWriteTimeUtc(path);
                if (saved == read) return;
                read = saved;
                var look = new Look();
                var unknown = new List<string>();
                if (!look.Read(File.ReadAllText(path), unknown))
                {
                    Debug.LogWarning("look.json cannot be read: the look stays as it is");
                    return;
                }
                if (unknown.Count > 0) Debug.LogWarning("look.json: not known, left out: " + string.Join(", ", unknown));
                Atmosphere.Use(look);
                Debug.Log("look.json read");
            }
            catch (IOException error)
            {
                Debug.LogWarning("look.json: " + error.Message);
            }
            catch (UnauthorizedAccessException error)
            {
                Debug.LogWarning("look.json: " + error.Message);
            }
        }
    }
}
