#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.Studio;
using Wildbrush.World;
using Debug = UnityEngine.Debug;

namespace Wildbrush.App
{
    /// <summary>
    /// <c>-adventure 77 -shots folder</c>: the map from above, then each kind of place in it from where one would
    /// come upon it, four times of the day, and a walk across the land with its frame times. Silent.
    /// </summary>
    internal sealed class AdventureShots : MonoBehaviour
    {
        private const int Step = 30;
        private StudioScreen studio;
        private string folder;
        private int number;

        public static void Start(StudioScreen studio, string folder)
        {
            var shots = studio.gameObject.AddComponent<AdventureShots>();
            shots.studio = studio;
            shots.folder = folder;
        }

        private void LateUpdate()
        {
            AudioListener.volume = 0f;
            AudioListener.pause = true;
        }

        private static IEnumerator Wait(float seconds)
        {
            for (int i = 0; i < seconds * Step; i++) yield return null;
        }

        private IEnumerator Picture(string name)
        {
            yield return Wait(1f);
            float until = Time.realtimeSinceStartup + 15f;
            while (studio.View.Waiting > 0 && Time.realtimeSinceStartup < until) yield return null;
            if (studio.View.Waiting > 0) Debug.LogWarning($"adventure shot {name}: {studio.View.Waiting} pieces of land still missing after 15 s");
            Application.targetFrameRate = -1;
            yield return null;
            var clock = Stopwatch.StartNew();
            double worst = 0, last = 0;
            const int frames = 30;
            for (int i = 0; i < frames; i++)
            {
                yield return null;
                double now = clock.Elapsed.TotalMilliseconds;
                worst = Math.Max(worst, now - last);
                last = now;
            }
            Application.targetFrameRate = Step;
            Vector3 at = studio.Walker != null ? studio.Walker.Position : Vector3.zero;
            Debug.Log($"adventure shot {++number:00}-{name}: frame {last / frames:F1} ms average, {worst:F1} ms worst, at {at.x:F0} {at.y:F1} {at.z:F0}");
            yield return new WaitForEndOfFrame();
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, $"{number:00}-{name}.jpg"), shot.EncodeToJPG(90));
            Destroy(shot);
        }

        private void Put(float x, float z, float yaw, float pitch) =>
            studio.Walker.Put(new Vector3(x, Mathf.Max(studio.World.Height(x, z), WorldData.WaterLevel), z), yaw, pitch, false);

        /// <summary>In front of a place, this far off, looking at it; turned aside a little so that it has depth.</summary>
        private void Before(in MapPlace place, float far, float aside, float pitch)
        {
            float a = (place.Yaw + aside) * Mathf.Deg2Rad;
            float x = place.X + Mathf.Sin(a) * far, z = place.Z + Mathf.Cos(a) * far;
            Put(x, z, Mathf.Atan2(place.X - x, place.Z - z) * Mathf.Rad2Deg, pitch);
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Step;
            Time.captureDeltaTime = 1f / Step;
            Scripted.TakeOver();
            studio.Quiet = true;
            yield return Wait(3f);
            while (studio.Moving) yield return null;
            WorldData world = studio.World;
            world.Stopped = true;
            Debug.Log($"adventure shots: world {world.Size} m, {world.Spots.Count} places");
            world.Hour = 8f;
            yield return Picture("start");

            var seen = new System.Collections.Generic.Dictionary<PlaceType, int>();
            foreach (MapPlace place in world.Spots)
            {
                seen.TryGetValue(place.Type, out int before);
                int most = place.Type == PlaceType.Cave || place.Type == PlaceType.Ruin ? 3 : 1;
                if (before >= most || place.Type == PlaceType.Start) continue;
                seen[place.Type] = before + 1;
                string name = $"{place.Type}{(most > 1 ? $"-{place.Look}" : "")}".ToLowerInvariant();
                float far = place.Type == PlaceType.Lake ? place.Radius + 4f : place.Type == PlaceType.RadioTower || place.Type == PlaceType.Lighthouse ? 42f
                    : place.Type == PlaceType.Cabin ? 19f : Mathf.Clamp(place.Radius + 3f, 7f, 20f);
                world.Hour = place.Type == PlaceType.Cabin ? 18.2f : place.Type == PlaceType.Camp ? 21.5f : place.Type == PlaceType.Lake ? 6.6f : 16.5f;
                Before(place, far, 24f, place.Type == PlaceType.RadioTower ? -14f : -1f);
                yield return Picture(name);
            }
            if (Spots.First(world, PlaceType.Cabin, out MapPlace cabin))
                foreach ((string name, float hour) in new[] { ("morning", 6.4f), ("noon", 12f), ("evening", 18.6f), ("night", 23.5f) })
                {
                    world.Hour = hour;
                    Before(cabin, 34f, -70f, 1f);
                    yield return Picture("day-" + name);
                }
            yield return Across(world);
            Application.Quit();
        }

        /// <summary>Straight over the land at running speed for forty seconds, with the frame rate let go.</summary>
        private IEnumerator Across(WorldData world)
        {
            world.Hour = 15f;
            Time.captureDeltaTime = 0f;
            Application.targetFrameRate = 120;
            float half = world.WalkRadius * .8f, x = -half * .7f, z = -half * .5f;
            const float speed = 5.5f, seconds = 40f;
            var clock = Stopwatch.StartNew();
            double last = 0, sum = 0, worst = 0;
            int frames = 0, late = 0, missing = 0;
            while (clock.Elapsed.TotalSeconds < seconds)
            {
                float dt = Mathf.Min(Time.deltaTime, .1f);
                x += speed * dt * .82f;
                z += speed * dt * .57f;
                Put(x, z, 55f, 0f);
                yield return null;
                double now = clock.Elapsed.TotalMilliseconds, frame = now - last;
                last = now;
                if (now < 2000) continue;
                sum += frame;
                worst = Math.Max(worst, frame);
                frames++;
                if (frame > 25) late++;
                missing = Mathf.Max(missing, studio.View.Waiting);
            }
            Debug.Log($"adventure walk: {frames} frames, {sum / frames:F1} ms average, {worst:F1} ms worst, {late} over 25 ms, most pieces waiting {missing}, memory {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() >> 20} MB, managed {GC.GetTotalMemory(false) >> 20} MB");
            Application.targetFrameRate = Step;
            Time.captureDeltaTime = 1f / Step;
            yield return Picture("after-the-walk");
        }
    }
}
#endif
