#if !UNITY_WEBGL || UNITY_EDITOR
using System.Collections;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Wildbrush.Studio;
using Wildbrush.World;
using Debug = UnityEngine.Debug;

namespace Wildbrush.App
{
    /// <summary>
    /// Pictures of the map page at the window's size: <c>-map folder</c>. Lighthouse Bay's sheet, a lake, a
    /// wood and a cabin drawn on it and the same place in the world, the "New world" leaf, the world it
    /// makes, and the map held while walking. Logs the longest frames. Silent; never touches a saved world.
    /// </summary>
    internal sealed class MapStills : MonoBehaviour
    {
        private StudioScreen studio;
        private string folder;
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private double last, longest;
        private float longestAt;

        public static void Start(StudioScreen studio, string folder)
        {
            var stills = studio.gameObject.AddComponent<MapStills>();
            stills.studio = studio;
            stills.folder = folder;
        }

        private void LateUpdate()
        {
            AudioListener.volume = 0f;
            AudioListener.pause = true;
            double now = clock.Elapsed.TotalMilliseconds;
            if (now - last > longest)
            {
                longest = now - last;
                longestAt = studio.MapMaking;
            }
            last = now;
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            Scripted.TakeOver();
            studio.Replace(Bay.Make());
            studio.World.Hour = 15f;
            studio.World.Stopped = true;
            studio.ShowWorld();
            yield return Seconds(4f);

            Reset();
            studio.PictureMap();
            yield return Painted();
            Report("bay map opened and painted");
            yield return Picture("1-bay-map");

            // Open ground in the west of the bay's land: a lake, a wood beside it, a cabin between.
            var spot = OpenGround();
            Debug.Log($"map: drawing round {spot}");
            Reset();
            studio.PictureStroke(MapTool.Lake, new[] { spot, spot + new Vector2(8f, 3f), spot + new Vector2(14f, 0f) });
            yield return Painted();
            studio.PictureStroke(MapTool.Woods, new[] { spot + new Vector2(-4f, 30f), spot + new Vector2(14f, 32f), spot + new Vector2(30f, 24f) });
            yield return Painted();
            studio.PictureStroke(MapTool.Cabin, new[] { spot + new Vector2(30f, -4f) });
            yield return Painted();
            Report("lake, wood and cabin drawn");
            yield return Picture("2-drawn-map");
            studio.ClosePages();
            studio.Orbit.Place(0f, 38f, 120f, new Vector3(spot.x + 12f, 0f, spot.y + 12f));
            studio.ShowWorld();
            yield return Seconds(3f);
            yield return Picture("2-drawn-3d");

            studio.PictureMap();
            yield return Painted();
            studio.PictureNewWorld("a foggy island with a lake");
            yield return Seconds(1f);
            yield return Picture("3-new-world-leaf");
            Reset();
            studio.PictureMake();
            while (studio.MapMaking >= 0f) yield return null;
            Report("world made by the page");
            Reset();
            yield return Painted();
            Report("made world's sheet painted");
            yield return Picture("3-made-map");
            studio.ClosePages();

            // The maker alone, step by step.
            WorldCode code = WorldCode.Of(WorldKind.Mountains, 4821);
            var made = new Made();
            var one = new Stopwatch();
            double worst = 0;
            float worstAt = 0f;
            int steps = 0;
            var building = WorldMaker.Steps(code, made).GetEnumerator();
            while (true)
            {
                one.Restart();
                bool more = building.MoveNext();
                double took = one.Elapsed.TotalMilliseconds;
                if (took > 30) Debug.Log($"timing: maker step {steps} at {(more ? building.Current : 1f):0.00} took {took:0} ms");
                if (took > worst)
                {
                    worst = took;
                    worstAt = more ? building.Current : 1f;
                }
                if (!more) break;
                steps++;
            }
            Debug.Log($"timing: maker {steps} steps, longest {worst:0} ms at share {worstAt:0.00}");
            one.Restart();
            studio.Replace(made.World);
            Debug.Log($"timing: taking the world on {one.Elapsed.TotalMilliseconds:0} ms");
            var painter = new MapPainter(made.World, new MapOptions { Width = 1280, Names = made.World.Names, Lettering = MapLayout.Lettering });
            worst = 0;
            int frames = 0;
            while (painter.Busy)
            {
                one.Restart();
                painter.Work(7f);
                worst = System.Math.Max(worst, one.Elapsed.TotalMilliseconds);
                frames++;
            }
            Debug.Log($"timing: sheet painter {frames} frames of work, longest {worst:0} ms");

            studio.ShowWorld();
            yield return Seconds(2f);
            studio.StepIn();
            while (studio.Moving) yield return null;
            // Walk a way, so that the held map has something in colour.
            Vector3 from = studio.Walker.Position;
            Vector3 way = Quaternion.Euler(0f, studio.Walker.Yaw, 0f) * Vector3.forward;
            for (int i = 0; i <= 8; i++)
            {
                Vector3 p = from + way * (i * 9f);
                if (made.World.Height(p.x, p.z) <= WorldData.WaterLevel) break;
                studio.Walker.Put(new Vector3(p.x, made.World.Height(p.x, p.z), p.z), studio.Walker.Yaw, -3f, false);
                yield return Seconds(.3f);
            }
            yield return Seconds(1f);
            Reset();
            studio.PictureMap();
            yield return Painted();
            Report("held map opened and painted");
            yield return Picture("3-held-map");
            Application.Quit();
        }

        /// <summary>A flat dry place with nothing on it, big enough for the drawing.</summary>
        private Vector2 OpenGround()
        {
            WorldData world = studio.World;
            var best = new Vector2(-60f, 0f);
            float least = float.MaxValue;
            for (int x = -110; x <= 70; x += 10)
            for (int z = -110; z <= 90; z += 10)
            {
                float low = float.MaxValue, high = float.MinValue;
                for (int i = 0; i <= 30; i += 5)
                for (int j = -5; j <= 30; j += 5)
                {
                    float h = world.Height(x + i, z + j);
                    low = Mathf.Min(low, h);
                    high = Mathf.Max(high, h);
                }
                if (low <= WorldData.WaterLevel + .5f) continue;
                float rough = high - low;
                if (rough >= least) continue;
                least = rough;
                best = new Vector2(x, z);
            }
            return best;
        }

        private void Reset()
        {
            longest = 0;
            last = clock.Elapsed.TotalMilliseconds;
        }

        private void Report(string what) =>
            Debug.Log($"timing: {what}: longest frame {longest:0} ms" + (longestAt >= 0f ? $" (making, share {longestAt:0.00})" : ""));

        private IEnumerator Painted()
        {
            yield return null;
            while (studio.MapBusy) yield return null;
            yield return null;
        }

        private static IEnumerator Seconds(float seconds)
        {
            float until = Time.unscaledTime + seconds;
            while (Time.unscaledTime < until) yield return null;
        }

        private IEnumerator Picture(string name)
        {
            yield return Seconds(.5f);
            while (studio.View.Waiting > 0) yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), shot.EncodeToPNG());
            Destroy(shot);
        }
    }
}
#endif
