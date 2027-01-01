using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.App
{
    /// <summary>
    /// <c>-measure folder</c>: stands twenty seconds in each of the game's heavy and resting places and writes
    /// frame time, graphics card time, picture size and step into measure.md, to be read beside nvidia-smi. The
    /// player's limits and settings hold: nothing is lifted. Silent.
    /// </summary>
    internal sealed class Measure : MonoBehaviour
    {
        private const float Each = 20f;
        private const int Number = 7;

        private StudioScreen studio;
        private Kit kit;
        private string folder;
        private AdventurePlay play;
        private readonly FrameTiming[] timing = new FrameTiming[1];
        private readonly List<string> lines = new List<string>();

        public static void Start(StudioScreen studio, Kit kit, string folder)
        {
            var measure = new GameObject("Measure").AddComponent<Measure>();
            measure.studio = studio;
            measure.kit = kit;
            measure.folder = folder;
            AudioListener.volume = 0f;
            Application.runInBackground = true;
            Directory.CreateDirectory(folder);
            measure.StartCoroutine(measure.Run());
        }

        private IEnumerator Run()
        {
            lines.Add("# What the game asks of this computer");
            lines.Add("");
            lines.Add($"{SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, {SystemInfo.graphicsMemorySize} MB, screen {Screen.width} x {Screen.height}, {PictureChoice.Graphics}, Frames: {PictureChoice.Frames}.");
            lines.Add("Each row is the mean of 20 seconds. A card time of \"-\" means the machine does not tell it.");
            lines.Add("");
            lines.Add("| from | place | frames drawn a second | ms a frame | card ms a frame | card busy | picture | step | in front |");
            lines.Add("|---|---|---|---|---|---|---|---|---|");
            lines.Insert(3, "Where \"in front\" says no, another window had the screen and nothing was drawn: click the game and run again.");

            yield return Scene("god mode from above", null);
            yield return Scene("walking in the woods by day", () => Woods(11f), Walk);
            yield return Scene("night with the lantern", () =>
            {
                Woods(23f);
                if (play.Me.Bag.Count(Tools.Lantern) == 0) play.Me.Bag.Add(Tools.Lantern);
                play.Get<IHands>()?.Hold(Tools.Lantern);
            }, Walk);
            yield return Scene("Esc page", studio.PictureMenu);
            studio.ShutPictureMenu();
            yield return null;
            Calm.PretendAway = true;
            yield return Scene("window not in front (as if)", null);
            Calm.PretendAway = false;

            // Made over several frames, so that the window answers meanwhile.
            var country = new WorldData(AdventureMaker.Fold(Number), WorldData.HugeSize, WorldPlans.Lands);
            foreach (float _ in AdventureMaker.Make(Number, 1, country)) yield return null;
            yield return Scene("big country", () => { Open(country, 11f); }, Walk);

            yield return Scene("title", () =>
            {
                studio.EndAdventure();
                TitleScreen.Open(studio);
            });
            Application.Quit();
        }

        private void Open(WorldData world, float hour)
        {
            world.Hour = hour;
            world.Stopped = true;
            play = AdventurePlay.New(studio, kit, world, AdventureMaker.Code(Number), 1, Path.Combine(folder, "measure.wild"));
        }

        /// <summary>Into the thickest of some spots about the middle.</summary>
        private void Woods(float hour)
        {
            if (play == null) Open(AdventureMaker.Whole(Number, 1), hour);
            WorldData world = play.World;
            world.Hour = hour;
            var trees = new List<Plant>();
            int most = -1;
            Vector2 at = default;
            for (float x = -200f; x <= 200f; x += 50f)
            for (float z = -200f; z <= 200f; z += 50f)
            {
                trees.Clear();
                Scatter.Trees(world, x - 15f, z - 15f, 30f, trees);
                if (trees.Count <= most) continue;
                most = trees.Count;
                at = new Vector2(x, z);
            }
            play.Walker.Put(new Vector3(at.x, world.Height(at.x, at.y), at.y), 0f, 0f, false);
        }

        /// <summary>A slow round, a metre and a bit a second, looking ahead.</summary>
        private void Walk(float seconds)
        {
            if (play?.Walker == null) return;
            float yaw = seconds * 9f;
            Vector3 feet = play.Walker.Position + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * (1.4f * Time.unscaledDeltaTime);
            feet.y = play.World.Height(feet.x, feet.z);
            play.Walker.Put(feet, yaw, 0f, false);
        }

        private IEnumerator Scene(string name, Action set, Action<float> each = null)
        {
            try { set?.Invoke(); }
            catch (Exception e)
            {
                Debug.LogWarning($"measure: {name}: {e}");
                lines.Add($"| - | {name} | could not be set up | | | | | | |");
                yield break;
            }
            // What the land still has to build is not counted.
            float until = Time.realtimeSinceStartup + 30f;
            yield return new WaitForSecondsRealtime(2f);
            while (studio.Settling && !studio.Backdrop && Time.realtimeSinceStartup < until) yield return null;

            string from = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            float began = Time.realtimeSinceStartup, seconds = 0f, card = 0f;
            int loops = 0, drawn = 0, cards = 0;
            while (seconds < Each)
            {
                each?.Invoke(seconds);
                FrameTimingManager.CaptureFrameTimings();
                yield return null;
                seconds = Time.realtimeSinceStartup - began;
                loops++;
                if (!OnDemandRendering.willCurrentFrameRender) continue;
                drawn++;
                if (FrameTimingManager.GetLatestTimings(1, timing) == 0 || timing[0].gpuFrameTime <= 0d) continue;
                card += (float)timing[0].gpuFrameTime;
                cards++;
            }
            string ms = cards > 0 ? (card / cards).ToString("F1", CultureInfo.InvariantCulture) : "-";
            string busy = drawn == 0 ? "0 %" : cards > 0 ? Mathf.RoundToInt(100f * card / cards * drawn / seconds / 1000f) + " %" : "-";
            lines.Add(string.Format(CultureInfo.InvariantCulture, "| {0} | {1} | {2:F0} | {3:F1} | {4} | {5} | {6} x {7} | {8} | {9} |",
                from, name, drawn / seconds, 1000f * seconds / Mathf.Max(1, loops), ms, busy, PictureChoice.Wide, PictureChoice.High, PictureChoice.Step,
                Application.isFocused ? "yes" : "no"));
            // Written as it goes: a run cut short still tells what it saw.
            File.WriteAllLines(Path.Combine(folder, "measure.md"), lines);
            // As a player sees it, with all that spares the card at work: runs that take pictures by themselves leave that out.
            if (Calm.PretendAway) yield break;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name.Replace(' ', '-') + ".png"));
            yield return null;
            yield return null;
        }
    }
}
