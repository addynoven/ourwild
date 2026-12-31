using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// <c>-sights folder</c>: a picture tour of what is new. Each scene is set up by its state, waits till it
    /// stands, is taken once as a 1920x1080 jpg, and the game quits. A scene that fails is written to sights.log
    /// and the next one is taken. Silent.
    /// </summary>
    public sealed partial class Sights : MonoBehaviour
    {
        private const float Most = 230f;

        private StudioScreen studio;
        private Kit kit;
        private string folder;
        private AdventurePlay play;
        private (int number, Season season, bool huge) open;
        private readonly List<string> log = new List<string>();

        /// <param name="part">1 or 2 for one half; 0 for both.</param>
        public static void Begin(StudioScreen studio, Kit kit, string folder, int part = 0)
        {
            var sights = new GameObject("Sights").AddComponent<Sights>();
            sights.studio = studio;
            sights.kit = kit;
            sights.folder = folder;
            sights.part = part;
            AudioListener.volume = 0f;
            Application.runInBackground = true;
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            Directory.CreateDirectory(folder);
            Application.logMessageReceived += sights.Heard;
            sights.StartCoroutine(sights.Tour());
        }

        private void Heard(string what, string trace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception) log.Add(what);
        }

        private WorldData World => play.World;
        private Lights Radio => play.Get<Lights>();

        private IEnumerator Tour()
        {
            if (part != 2) yield return First();
            if (part != 1) yield return Second();
            File.WriteAllLines(Path.Combine(folder, part == 0 ? "sights.log" : $"sights-{part}.log"), log);
            Application.logMessageReceived -= Heard;
            Application.Quit();
        }

        private IEnumerator First()
        {
            string[] lands = { "valley", "coast", "islands", "mountains", "river" };
            for (int i = 0; i < lands.Length; i++)
                yield return Scene($"cabin-{lands[i]}", Seed((LandKind)i), Season.Autumn, 17f, Cabin);

            int coast = Seed(LandKind.Coast);
            yield return Scene("lighthouse-unlit-closed-fog", coast, Season.Autumn, 19f, () => Lighthouse(false), "1_answered");
            yield return Scene("lighthouse-lit-beam", coast, Season.Autumn, 21f, () => Lighthouse(true), "1_answered", "1_there", "1_lit");
            yield return Scene("ferry-light", coast, Season.Autumn, 18f, () => At(2, 12f, 3f), "1_lit", "2_answered", "2_there", "2_chain", "2_lit");
            yield return Scene("cave-or-ruin-light", coast, Season.Autumn, 12f, () => At(3, 3.5f, .8f),
                "1_lit", "2_lit", "3_answered", "3_there", "3_rope", "3_mirror0", "3_mirror1", "3_lit");
            yield return Scene("sunken-village-risen", coast, Season.Autumn, 7f, () => At(4, 19f, 5f),
                "1_lit", "2_lit", "3_lit", "4_answered", "4_there", "4_lit");
            yield return Scene("ida-at-the-door", coast, Season.Autumn, 8f, Door,
                "1_lit", "2_lit", "3_lit", "4_lit", "5_answered", "5_there", "5_held", "5_lit");
            yield return Scene("radio-line-on-screen", coast, Season.Autumn, 17.5f, () =>
            {
                Cabin();
                play.Speaks = Radio;
                studio.OnlyAdventure = true;
                Radio.Hush();
                Radio.Say("Is somebody in my cabin?");
            });

            int valley = Seed(LandKind.Valley);
            foreach (Season season in new[] { Season.Spring, Season.Summer, Season.Autumn, Season.Winter })
                yield return Scene($"season-{season.ToString().ToLowerInvariant()}-soft-fog", valley, season, 10f, Cabin);
            yield return Scene("night-at-the-cabin", valley, Season.Summer, 23f, Cabin);
            yield return Scene("frozen-lake", valley, Season.Winter, 11f, () => Place(PlaceType.Lake, 1.3f, 5f));
            yield return Scene("bear-den", valley, Season.Summer, 12f, () => Place(PlaceType.BearDen, 1f, 2f));

            // The big country last: it is the longest to make.
            yield return Scene("big-country-4km-from-a-hill", valley, Season.Summer, 11f, FromAHill, true);
        }

        private static int Seed(LandKind kind)
        {
            for (int n = 1; n < 500; n++)
                if (BigMaker.LandOf(AdventureMaker.Fold(n)) == kind)
                    return n;
            return 1;
        }

        /// <summary>One scene. Whatever it throws is noted and the tour goes on.</summary>
        private IEnumerator Scene(string name, int number, Season season, float hour, Action view, params string[] flags) =>
            Scene(name, number, season, hour, view, false, flags);

        private IEnumerator Scene(string name, int number, Season season, float hour, Action view, bool huge, params string[] flags)
        {
            if (Time.realtimeSinceStartup > Most * (part == 0 ? 2f : 1f))
            {
                log.Add(name + ": no time left");
                yield break;
            }
            // What the last scene did every frame ends with its adventure.
            every = null;
            // No words over a picture, but where they are the picture.
            studio.Quiet = name != "radio-line-on-screen" && name != "4km-paper-map";
            studio.OnlyAdventure = false;
            // A scene with flags of its own starts from a new adventure.
            if (!Try(name, () => Open(number, season, hour, flags.Length > 0, huge))) yield break;
            yield return Stands();
            if (!Try(name, () =>
            {
                foreach (string flag in flags) play.State.Known.Add("lights_" + flag);
            })) yield break;
            // The lamps and what stands by them are laid in the frames after the flags.
            yield return null;
            yield return null;
            shootAfter = 0f;
            every = null;
            if (!Try(name, view)) yield break;
            if (shootAfter > 0f) yield return new WaitForSeconds(shootAfter);
            else yield return Stands();
            yield return Take(name);
        }

        private IEnumerator Take(string name)
        {
            yield return new WaitForEndOfFrame();
            Try(name, () =>
            {
                Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(folder, name + ".jpg"), picture.EncodeToJPG(90));
                Destroy(picture);
                Debug.Log("sight " + name);
            });
        }

        private bool Try(string name, Action act)
        {
            try
            {
                act();
                return true;
            }
            catch (Exception e)
            {
                log.Add(name + ": " + e);
                Debug.LogWarning("sight " + name + " failed: " + e.Message);
                return false;
            }
        }

        private void Open(int number, Season season, float hour, bool anew, bool huge)
        {
            if (anew || play == null || open != (number, season, huge))
            {
                play = null;
                WorldData world = huge ? Country(number) : AdventureMaker.Whole(number, 1);
                world.Season = season;
                world.Hour = hour;
                world.Stopped = true;
                play = AdventurePlay.New(studio, kit, world, AdventureMaker.Code(number), 1, Path.Combine(folder, "sights.wild"));
                open = (number, season, huge);
            }
            World.Hour = hour;
            World.Stopped = true;
        }

        private static WorldData Country(int number)
        {
            var making = new LandMaking(number, AdventureMaker.Code(number), true);
            float until = Time.realtimeSinceStartup + 60f;
            while (!making.Made && Time.realtimeSinceStartup < until) making.Step(1f);
            if (!making.Made) throw new TimeoutException("the big country was not made in a minute");
            return making.World;
        }

        private void FromAHill()
        {
            Vector3 top = Ground(0f, 0f, 0f);
            for (float x = -900f; x <= 900f; x += 60f)
            for (float z = -900f; z <= 900f; z += 60f)
                if (World.Height(x, z) > top.y)
                    top = Ground(x, z, 0f);
            MapPlace home = Home();
            Look(top + Vector3.up * 14f, Ground(home.X, home.Z, 0f));
        }

        private IEnumerator Stands()
        {
            float until = Time.realtimeSinceStartup + 8f;
            yield return new WaitForSecondsRealtime(1.5f);
            while ((studio.Settling || studio.View.Waiting > 0) && Time.realtimeSinceStartup < until) yield return null;
        }

        /// <summary>The eye at <paramref name="from"/>, looking at <paramref name="at"/>.</summary>
        private void Look(Vector3 from, Vector3 at)
        {
            // Under the ground (a cave) it stays where it was put.
            if (from.y >= World.Height(from.x, from.z)) from = Clear(from, at);
            Vector3 way = at - from;
            float yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg;
            play.Walker.Put(from - Vector3.up * 1.65f, yaw, pitch, true);
        }

        /// <summary>
        /// The nearest place round the target, at about this distance, with no branches within four metres of
        /// the eye and nothing before the target; failing that the one with the least in the way.
        /// </summary>
        private Vector3 Clear(Vector3 from, Vector3 at)
        {
            var out_ = new Vector2(from.x - at.x, from.z - at.z);
            float far = out_.magnitude, first = Mathf.Atan2(out_.x, out_.y);
            float up = from.y - Mathf.Max(World.Height(from.x, from.z), WorldData.WaterLevel);
            float half = Mathf.Min(far * 1.25f + 10f, 90f);
            var trees = new List<Plant>();
            Scatter.Trees(World, at.x - half, at.z - half, half * 2f, trees);
            Vector3 best = from;
            int fewest = int.MaxValue;
            // Round first, then nearer and farther, then higher: over the woods if there is no way through.
            foreach (float rise in new[] { 0f, 3f, 8f, 16f })
            foreach (float share in new[] { 1f, .75f, 1.25f })
            for (int i = 0; i < 24; i++)
            {
                float a = first + (i + 1) / 2 * (i % 2 == 0 ? 1f : -1f) * Mathf.PI / 12f;
                Vector3 eye = i == 0 && rise == 0f && share == 1f ? from
                    : Ground(at.x + Mathf.Sin(a) * far * share, at.z + Mathf.Cos(a) * far * share, up + rise);
                int hidden = Hidden(eye, at, trees, 2.5f, fewest);
                if (hidden >= fewest) continue;
                fewest = hidden;
                best = eye;
                if (hidden == 0) return best;
            }
            return best;
        }

        /// <summary>How much is in the way: branches by the eye, trunks and crowns and land before the target.
        /// Trees within <paramref name="own"/> metres of the target are the target. Counts no further than
        /// <paramref name="enough"/>.</summary>
        private int Hidden(Vector3 eye, Vector3 at, List<Plant> trees, float own, int enough)
        {
            int count = 0;
            var line = new Vector2(at.x - eye.x, at.z - eye.z);
            float length = Mathf.Max(line.sqrMagnitude, .01f);
            foreach (Plant tree in trees)
            {
                if (count >= enough) return count;
                var off = new Vector2(tree.X - eye.x, tree.Z - eye.z);
                float crown = Mathf.Max(tree.Width * .4f, .3f + tree.Height * .012f), top = tree.Y + tree.Height;
                if (eye.y < top && off.magnitude - crown < 4f) count++;
                float t = Vector2.Dot(off, line) / length;
                if (t <= 0f || t >= 1f || (off - line).magnitude < own) continue;
                if ((off - line * t).magnitude >= crown) continue;
                float high = Mathf.Lerp(eye.y, at.y, t);
                if (high < top && high > tree.Y) count++;
            }
            for (int i = 1; i < 16; i++)
            {
                Vector3 p = Vector3.Lerp(eye, at, i / 18f);
                if (World.Height(p.x, p.z) > p.y) count++;
            }
            return count;
        }

        private Vector3 Ground(float x, float z, float up) =>
            new Vector3(x, Mathf.Max(World.Height(x, z), WorldData.WaterLevel) + up, z);

        private MapPlace Home()
        {
            if (!Spots.First(World, PlaceType.Cabin, out MapPlace cabin)) throw new InvalidOperationException("no cabin");
            return cabin;
        }

        private void Cabin()
        {
            MapPlace home = Home();
            float a = (home.Yaw + 25f) * Mathf.Deg2Rad;
            Look(Ground(home.X + Mathf.Sin(a) * 19f, home.Z + Mathf.Cos(a) * 19f, 4f), Ground(home.X, home.Z, 2f));
        }

        private void Door()
        {
            MapPlace home = Home();
            float a = (home.Yaw + 8f) * Mathf.Deg2Rad;
            Look(Ground(home.X + Mathf.Sin(a) * 9f, home.Z + Mathf.Cos(a) * 9f, 2.2f), Ground(home.X + Mathf.Sin(a) * 4f, home.Z + Mathf.Cos(a) * 4f, 1.6f));
        }

        private void Lighthouse(bool lit)
        {
            Vector3 lamp = Radio.LampOf(1);
            MapPlace home = Home();
            Vector3 towards = new Vector3(home.X - lamp.x, 0f, home.Z - lamp.z).normalized;
            float far = lit ? 45f : 32f;
            Look(Ground(lamp.x + towards.x * far, lamp.z + towards.z * far, 5f), lamp - Vector3.up * 4f);
        }

        /// <summary>The lamp of a chapter, from the cabin's side.</summary>
        private void At(int chapter, float far, float up)
        {
            Vector3 lamp = Radio.LampOf(chapter);
            MapPlace home = Home();
            Vector3 towards = new Vector3(home.X - lamp.x, 0f, home.Z - lamp.z).normalized;
            Look(lamp + towards * far + Vector3.up * up, lamp);
        }

        private void Place(PlaceType type, float far, float up)
        {
            if (!Spots.First(World, type, out MapPlace place)) throw new InvalidOperationException("no " + type);
            float a = place.Yaw * Mathf.Deg2Rad, away = Mathf.Max(10f, place.Radius * far);
            Look(Ground(place.X + Mathf.Sin(a) * away, place.Z + Mathf.Cos(a) * away, up), Ground(place.X, place.Z, .5f));
        }
    }
}
