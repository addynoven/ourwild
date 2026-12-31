using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Explore;
using Wildbrush.Land;
using Wildbrush.Wildlife;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    /// <summary>
    /// A game played on foot in a world of its own (Features/Adventure/Play). The screen does the walking,
    /// boats, sleep, sound, weather, map and photos as always; this adds to it. Null in the other modes.
    /// </summary>
    public interface IAdventure
    {
        void Begin(StudioScreen studio);
        /// <summary><see cref="Begin"/> a piece at a time, for a screen with a bar; each value is the share done.</summary>
        IEnumerable<float> Beginning(StudioScreen studio);
        /// <summary>Once a frame on foot, after the walker and the camera have moved; not under a page.</summary>
        void Tick(Keyboard keys, Mouse mouse, float step);
        /// <summary>The same under a page and in bed: things go on and are drawn, but nobody acts.</summary>
        void Under(float step);
        /// <summary>From OnGUI, over the world and under pages.</summary>
        void Draw();
        /// <summary>E was pressed. True when it was used.</summary>
        bool Press();
        /// <summary>False while others are still up: who lies in bed waits.</summary>
        bool MaySleep();
        /// <summary>"E  pick berries", or null while there is nothing to do; and where that is.</summary>
        string Hint { get; }
        Vector3 HintAt { get; }
        /// <summary>Real seconds one hour takes at this hour.</summary>
        float Pace(float hour);
        /// <summary>The bed: the night is over.</summary>
        void Slept();
        /// <summary>Before the world is saved: put what it knows into <see cref="WorldData.Blocks"/>.</summary>
        void Keep();
        void End();
    }

    public sealed partial class StudioScreen
    {
        private string ownPath;

        public IAdventure Adventure { get; private set; }
        public Camera View3 => view;
        public DayClock Clock => clock;
        public WildlifeView Creatures => creatures;

        /// <summary>The one question about the painter's powers (<see cref="Powers"/>).</summary>
        public bool May(Power power) => Powers.Allowed(power, Adventure != null);

        /// <summary>Leave the player's own world (it is saved) and set out in this one, kept in this file.</summary>
        public void BeginAdventure(WorldData world, string path, IAdventure adventure)
        {
            if (Adventure != null) EndAdventure();
            if (!Visiting) PageHidden();
            ShutPage();
            Visiting = false;
            ownPath = savePath;
            savePath = path;
            Swap(world);
            Adventure = adventure;
            if (Spots.First(World, PlaceType.Start, out MapPlace start) && !World.Left.HasValue)
                World.Left = new Departure { X = start.X, Y = World.Height(start.X, start.Z), Z = start.Z, Yaw = start.Yaw };
            // An older build let one fly in a story, and stop its clock.
            if (World.Left is Departure aloft)
            {
                aloft.Flying = false;
                World.Left = aloft;
            }
            World.Stopped = false;
            Walker = World.Left.HasValue ? new Explorer(World, World.Left.Value, life) : new Explorer(World, Vector3.zero, 0f, life);
            Walker.Earthbound = true;
            if (!Scenery.PhoneLook.On) Walker.Boulders = new Scenery.Boulders(World).Round;
            ring.Hide();
            travel = -1f;
            climbing = false;
            Hold(true);
            Arrived();
            if (!Gently) View.Finish(Walker.Position, view, true);
            Departure? left = World.Left;
            if (Gently)
            {
                // The view is still loading: the parts begin after it, under the same bar.
                entering = Entry(entering, adventure, left).GetEnumerator();
                Settling = true;
                return;
            }
            adventure.Begin(this);
            // The parts have built the cabin and the caves only now.
            if (left.HasValue) Walker.Back(left.Value);
        }

        private IEnumerable<float> Entry(IEnumerator<float> land, IAdventure adventure, Departure? left)
        {
            while (land != null && land.MoveNext()) yield return land.Current * .6f;
            while (!Scenery.ShaderWarm.Done)
            {
                Scenery.ShaderWarm.Step();
                yield return .6f;
            }
            foreach (float share in adventure.Beginning(this)) yield return .6f + .4f * share;
            if (left.HasValue) Walker.Back(left.Value);
        }

        /// <summary>
        /// The adventure being played is kept in this file from now on.
        /// Its own file is saved once more just before, and not touched after.</summary>
        public void KeepAdventureIn(string path)
        {
            Save();
            savePath = path;
        }

        /// <summary>For the picture tour: out of any adventure into this world, seen from above. It is kept in
        /// this file from now on, so that the player's own is never written over.</summary>
        internal void ShowForPictures(WorldData world, string path)
        {
            EndAdventure();
            savePath = ownPath = path;
            Swap(world);
        }

        /// <summary>Back to the player's own world, seen from above.</summary>
        public void EndAdventure()
        {
            StopEntering();
            if (Adventure == null) return;
            PageHidden();
            ShutPage();
            Adventure.End();
            Adventure = null;
            clock.Pace = DayClock.SecondsPerHour;
            savePath = ownPath;
            Swap(LoadOrNew());
        }

        /// <summary>A page of the adventure: the same key, Esc, or the page itself closes it.</summary>
        public void Show(Func<IStudioPage> page, Key key = Key.None)
        {
            if (page == null || PageOpen || Moving || sleeping >= 0f) return;
            OpenPage(page, key);
        }

        /// <summary>A line of words in the middle, for so long.</summary>
        public void Tell(string words, float seconds = 2.5f) => Say(words, seconds);
        public bool Asleep => sleeping >= 0f;
        /// <summary>Save soon.</summary>
        public void KeepSoon() => Edited();

        private void AdventureTick(Keyboard keys, Mouse mouse)
        {
            if (Adventure == null || Walker == null || Moving) return;
            clock.Pace = Mathf.Max(1f, Adventure.Pace(World.Hour));
            float step = Mathf.Min(Time.deltaTime, .05f);
            if (!PageOpen && sleeping < 0f)
            {
                Adventure.Tick(keys, mouse, step);
                return;
            }
            // The walker stands still and does not set the camera, and the hands move it a little in every frame.
            view.transform.SetPositionAndRotation(Walker.Eye, Quaternion.Euler(Walker.Pitch, Walker.Yaw, 0));
            Adventure.Under(step);
        }
    }
}
