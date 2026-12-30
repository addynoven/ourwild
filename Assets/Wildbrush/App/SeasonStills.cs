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
    /// Pictures of the seasons and of water on high ground: <c>-seasons folder</c>. Lighthouse Bay and a made
    /// forest world in the four seasons, winter tracks and night, an autumn dawn, a drawn lake from its shore,
    /// and a made world of land only. Logs frame times. Silent; never touches a saved world.
    /// </summary>
    internal sealed class SeasonStills : MonoBehaviour
    {
        private StudioScreen studio;
        private string folder;

        public static void Start(StudioScreen studio, string folder)
        {
            var stills = studio.gameObject.AddComponent<SeasonStills>();
            stills.studio = studio;
            stills.folder = folder;
        }

        private void LateUpdate()
        {
            AudioListener.volume = 0f;
            AudioListener.pause = true;
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Scripted.TakeOver();
            studio.Quiet = true;
            yield return Seconds(2f);

            var worlds = new (string name, WorldData world)[]
            {
                ("bay", Bay.Make()), ("woods", WorldMaker.Make(WorldCode.Of(WorldKind.DeepWoods, 4821)))
            };
            foreach ((string name, WorldData world) in worlds)
            {
                yield return Show(world, 15f);
                studio.StepIn();
                while (studio.Moving) yield return null;
                foreach (Season season in new[] { Season.Summer, Season.Autumn, Season.Winter, Season.Spring })
                {
                    studio.World.Season = season;
                    yield return Seconds(10f);
                    yield return FrameTime($"{name} {season}");
                    yield return Picture($"season-{name}-{(int)season}-{season}");
                }
                if (name != "woods") continue;

                // Walk a little way in the snow, then look back at the tracks.
                studio.World.Season = Season.Winter;
                yield return Seconds(2f);
                Vector3 from = studio.Walker.Position;
                float yaw = studio.Walker.Yaw;
                Vector3 way = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                Vector3 at = from;
                for (int i = 1; i <= 40; i++)
                {
                    at = from + way * (i * .35f);
                    at.y = studio.World.Height(at.x, at.z);
                    studio.Walker.Put(at, yaw, 12f, false);
                    yield return Seconds(.06f);
                }
                studio.Walker.Put(at, yaw + 180f, 22f, false);
                yield return Seconds(1f);
                yield return Picture("winter-tracks");
                studio.Walker.Put(from, yaw, -3f, false);
                studio.World.Hour = 23f;
                yield return Seconds(3f);
                yield return Picture("winter-night");
                studio.World.Season = Season.Autumn;
                studio.World.Hour = 6.5f;
                yield return Seconds(10f);
                yield return Picture("autumn-dawn");
            }

            WorldData snowed = Bay.Make();
            snowed.Season = Season.Winter;
            yield return Show(snowed, 15f);
            yield return Seconds(8f);
            Cabin cabin = studio.World.Cabins[0];
            studio.Orbit.Place(35f, 35f, 26f, new Vector3(cabin.X, studio.World.Height(cabin.X, cabin.Z), cabin.Z));
            studio.ShowWorld();
            yield return Seconds(3f);
            yield return Picture("winter-cabin-above");

            // The bay's high ground with a lake, a wood and a cabin drawn on it, seen from the lake's shore.
            yield return Show(Bay.Make(), 15f);
            var spot = new Vector2(-110f, 20f);
            studio.PictureMap();
            yield return Seconds(1f);
            studio.PictureStroke(MapTool.Lake, new[] { spot, spot + new Vector2(8f, 3f), spot + new Vector2(14f, 0f) });
            studio.PictureStroke(MapTool.Woods, new[] { spot + new Vector2(-4f, 30f), spot + new Vector2(14f, 32f), spot + new Vector2(30f, 24f) });
            studio.PictureStroke(MapTool.Cabin, new[] { spot + new Vector2(30f, -4f) });
            while (studio.MapBusy) yield return null;
            yield return Picture("lake-map");
            studio.ClosePages();
            studio.Orbit.Place(0f, 38f, 120f, new Vector3(spot.x + 12f, 0f, spot.y + 12f));
            studio.ShowWorld();
            yield return Seconds(3f);
            yield return Picture("lake-3d");
            studio.StepIn();
            while (studio.Moving) yield return null;
            // South of the lake, the first dry ground, looking north over it.
            var lake = spot + new Vector2(7f, 1f);
            float south = 6f;
            while (south < 60f && studio.World.Height(lake.x, lake.y - south) < WorldData.WaterLevel + .3f) south += 1f;
            var shore = new Vector3(lake.x, studio.World.Height(lake.x, lake.y - south - 2f), lake.y - south - 2f);
            studio.Walker.Put(shore, 0f, -8f, false);
            yield return Seconds(3f);
            yield return Picture("lake-eye");

            // Water painted by the 3D brush on raised ground.
            foreach (float high in new[] { 8f, 20f })
            {
                yield return Show(new WorldData(77), 15f);
                for (int n = 0; n < 60 && studio.World.Height(0f, 0f) < high; n++)
                {
                    for (int i = 0; i <= 8; i++)
                    {
                        studio.Draw(Tool.Hills, 30f, new Vector2(i * 3f - 12f, 0f), i == 0);
                        yield return null;
                    }
                    studio.Lift();
                }
                float got = studio.World.Height(0f, 0f);
                studio.Orbit.Place(0f, 40f, 90f, Vector3.zero);
                studio.ShowWorld();
                yield return Seconds(2f);
                var clock = new Stopwatch();
                double longest = 0, stroke = 0;
                for (int i = 0; i <= 30; i++)
                {
                    clock.Restart();
                    studio.Draw(Tool.Water, 7f, new Vector2(-15f + i, 0f), i == 0);
                    stroke = System.Math.Max(stroke, clock.Elapsed.TotalMilliseconds);
                    yield return null;
                    longest = System.Math.Max(longest, clock.Elapsed.TotalMilliseconds);
                }
                studio.Lift();
                Debug.Log($"timing: water on ground {got:0.0} m high: longest frame {longest:0} ms, of which the dab {stroke:0} ms");
                yield return Seconds(3f);
                yield return Picture($"water-on-{high:0}m");
            }

            var reading = WorldWords.Read("only land with lakes and a cabin");
            Debug.Log($"made from words: {reading.Code} ({string.Join(", ", reading.Understood)})");
            yield return Show(WorldMaker.Make(reading.Code), 15f);
            studio.Orbit.Place(0f, 40f, 300f, new Vector3(0f, 0f, -20f));
            studio.ShowWorld();
            yield return Seconds(2f);
            yield return Picture("only-land-above");
            studio.StepIn();
            while (studio.Moving) yield return null;
            yield return Seconds(3f);
            yield return Picture("only-land-eye");
            Application.Quit();
        }

        private IEnumerator Show(WorldData world, float hour)
        {
            studio.Replace(world);
            studio.World.Hour = hour;
            studio.World.Stopped = true;
            studio.ShowWorld();
            yield return Seconds(3f);
        }

        private static IEnumerator FrameTime(string what)
        {
            float until = Time.unscaledTime + 3f;
            var clock = Stopwatch.StartNew();
            int frames = 0;
            while (Time.unscaledTime < until)
            {
                yield return null;
                frames++;
            }
            Debug.Log($"timing: {what}: {clock.Elapsed.TotalMilliseconds / Mathf.Max(1, frames):0.0} ms a frame over {frames}");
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
