using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Scenery;
using Wildbrush.Sound;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    /// <summary>The empty places of <see cref="StudioPages"/>, and what a page may ask of the screen.</summary>
    public sealed partial class StudioScreen
    {
        /// <summary>How fast the look moves on to another season, in seasons a second.</summary>
        private const float SeasonSpeed = .5f;

        private IStudioPage page;
        private Func<IStudioPage> pageFrom;
        private float season;
        private GUIStyle button;

        public bool PageOpen => page != null;
        /// <summary>The one brush of this world, with its undo: pages paint with it too.</summary>
        public Painting Brush => brush;

        private static string MapHelp => StudioPages.Map != null ? "M map  ·  " : "";
        private static string MuteName => StudioPages.Map != null ? "N" : "M";

        /// <summary>A page painted here: draw it again and save it.</summary>
        public void Painted(Area area) => Changed(area);

        /// <summary>A page changed what is not paint (names, the season): save it.</summary>
        public void Edited() => saveAt = Time.unscaledTime + SaveAfter;

        public void Undo() => Took(brush.Undo());
        public void Redo() => Took(brush.Redo());

        /// <summary>Take on a whole other world, in the same object; undo takes it back.</summary>
        public void Replace(WorldData next)
        {
            if (Visiting || next == null) return;
            // Nobody stays standing in a world that is gone.
            if (Walker != null)
            {
                Walker = null;
                travel = -1f;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            Took(brush.Replace(next));
            // A made world comes with its own hour; only undo leaves the clock as it is.
            World.Hour = next.Hour;
        }

        private void Took(Area area)
        {
            if (!brush.WasWhole || area.Empty)
            {
                Changed(area);
                return;
            }
            Herd.Animals.Clear();
            changed = new Area();
            View.Load(World);
            Edited();
        }

        private void ShowSeason()
        {
            season = (int)World.Season;
            Atmosphere.Season(season);
        }

        private void GlideSeason()
        {
            // The short way round the year.
            season = Mathf.Repeat(Mathf.MoveTowardsAngle(season * 90f, (int)World.Season * 90f, Time.unscaledDeltaTime * SeasonSpeed * 90f) / 90f, 4f);
            Atmosphere.Season(season);
        }

        private static void MuteKeyFollows()
        {
            Soundscape.MuteKey = StudioPages.Map != null ? Key.N : Key.M;
            Soundscape.Typing = false;
        }

        /// <summary>Open, run and close pages. True while the keys and the pointer are a page's.</summary>
        private bool RunPage(Keyboard keys, Mouse mouse)
        {
            if (page == null)
            {
                if (keys == null || Moving || sleeping >= 0f || Quiet) return false;
                if (StudioPages.Map != null && keys.mKey.wasPressedThisFrame) OpenPage(StudioPages.Map);
                else if (StudioPages.BrushMaker != null && Walker == null && !Visiting && keys.bKey.wasPressedThisFrame)
                    OpenPage(StudioPages.BrushMaker);
                return page != null;
            }
            Key own = pageFrom == StudioPages.Map ? Key.M : Key.B;
            bool leave = keys != null && (keys.escapeKey.wasPressedThisFrame || !page.Typing && keys[own].wasPressedThisFrame);
            if (leave || !page.Tick(keys, mouse)) ShutPage();
            else Soundscape.Typing = page.Typing;
            // This frame's keys were the page's, also the one that closed it.
            return true;
        }

        private void OpenPage(Func<IStudioPage> from)
        {
            brush.End();
            ring.Hide();
            aim = null;
            pageFrom = from;
            page = from();
            if (page == null) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            page.Open(this);
        }

        private void ShutPage()
        {
            if (page == null) return;
            IStudioPage shut = page;
            page = null;
            Soundscape.Typing = false;
            brush.End();
            shut.Close();
            if (Walker == null) return;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private bool DrawPage()
        {
            if (page == null) return false;
            GUI.color = new Color(.05f, .07f, .17f, .6f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            page.Draw();
            return true;
        }

        /// <summary>The words at the top right, one for each place that is filled; empty while there is none.</summary>
        private List<(string words, Action press)> Buttons()
        {
            var all = new List<(string, Action)>();
            if (Walker != null || Moving || Quiet || Shutter) return all;
            if (StudioPages.Map != null) all.Add(("Map  M", () => OpenPage(StudioPages.Map)));
            if (Visiting) return all;
            if (StudioPages.BrushMaker != null) all.Add(("Brushes  B", () => OpenPage(StudioPages.BrushMaker)));
            if (StudioPages.NewWorld != null) all.Add(("New world", () => Replace(StudioPages.NewWorld())));
            return all;
        }

        /// <summary>Where the button stands, y from the top; the first is the leftmost.</summary>
        private static Rect ButtonAt(int i, int of)
        {
            float tall = Small * 2.2f, wide = Small * 8f, gap = Small * .6f;
            return new Rect(Screen.width - (of - i) * (wide + gap), Small * 3f, wide, tall);
        }

        /// <summary>True while the pointer is on a button and not on the land.</summary>
        private bool ButtonsTake(Mouse mouse, Vector2 pointer)
        {
            if (brush.Stroking) return false;
            var at = new Vector2(pointer.x, Screen.height - pointer.y);
            List<(string words, Action press)> all = Buttons();
            for (int i = 0; i < all.Count; i++)
                if (ButtonAt(i, all.Count).Contains(at))
                {
                    if (mouse.leftButton.wasPressedThisFrame) all[i].press();
                    return true;
                }
            return false;
        }

        private void DrawButtons()
        {
            List<(string words, Action press)> all = Buttons();
            if (all.Count == 0) return;
            if (button == null) button = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
            button.fontSize = Small;
            button.normal.textColor = new Color(1f, .94f, .86f, .9f);
            for (int i = 0; i < all.Count; i++)
            {
                Rect at = ButtonAt(i, all.Count);
                GUI.color = new Color(.08f, .09f, .2f, .42f);
                GUI.DrawTexture(at, Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(at, all[i].words, button);
            }
        }
    }
}
