using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Scenery;
using Wildbrush.Sound;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    /// <summary>A page that stands (the title): no key closes it and the picture behind it is not dimmed.</summary>
    public interface IStandingPage { }

    /// <summary>A sheet of paper over an adventure: the land behind it may be a held picture.</summary>
    public interface IPaperPage { }

    /// <summary>The empty places of <see cref="StudioPages"/>, and what a page may ask of the screen.</summary>
    public sealed partial class StudioScreen
    {
        private IStudioPage page;
        private Key pageKey;

        /// <summary>Esc on foot in an adventure with no page open; null from it, and nothing opens.</summary>
        public static Func<IStudioPage> EscapePage;

        public bool PageOpen => page != null;
        public bool PaperOpen => page is IPaperPage;
        /// <summary>The Esc page, for pictures by script.</summary>
        public void PictureMenu() => Show(EscapePage?.Invoke() is IStudioPage made ? () => made : null);
        public void ShutPictureMenu() => ShutPage();
        /// <summary>The one brush of this world, with its undo: pages paint with it too.</summary>
        public Painting Brush => brush;

        private const string MapHelp = "M map  ·  ", MuteName = "N";

        /// <summary>A page painted here: draw it again and save it.</summary>
        public void Painted(Area area) => Changed(area);

        /// <summary>A page changed what is not paint (names, the season): save it.</summary>
        public void Edited() => saveAt = Time.unscaledTime + SaveAfter;

        // Saved even when no ground changed: the step taken back may have been the season.
        public void Undo()
        {
            if (!May(Wildbrush.Explore.Power.Undo)) return;
            Took(brush.Undo(), World.Big);
            Edited();
        }

        public void Redo()
        {
            if (!May(Wildbrush.Explore.Power.Undo)) return;
            Took(brush.Redo(), World.Big);
            Edited();
        }

        /// <summary>Take on a whole other world, in the same object; undo takes it back.</summary>
        public void Replace(WorldData next) => Put(next, next != null && next.Big, true);

        /// <summary><paramref name="gently"/>: shown a piece at a time under the bar. <paramref name="undo"/>: a copy
        /// of the world before is kept for undo; a large one takes a moment to copy.</summary>
        private void Put(WorldData next, bool gently, bool undo)
        {
            if (Visiting || next == null || !May(Wildbrush.Explore.Power.ReplaceWorld)) return;
            StopEntering();
            // Nobody stays standing in a world that is gone.
            if (Walker != null)
            {
                Walker = null;
                travel = -1f;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            if (undo) Took(brush.Replace(next), gently);
            else
            {
                brush.End();
                World.CopyFrom(next);
                ShowWhole(gently);
            }
            // A made world comes with its own hour; only undo leaves the clock as it is.
            World.Hour = next.Hour;
        }

        private void Took(Area area, bool gently)
        {
            if (!brush.WasWhole || area.Empty)
            {
                Changed(area);
                return;
            }
            ShowWhole(gently);
        }

        private void ShowWhole(bool gently)
        {
            Herd.Animals.Clear();
            prints?.Clear(World);
            changed = new Area();
            Orbit.Fit();
            if (gently) BeginEntering(View.Loading(World, () => Walker != null ? Walker.Position : Orbit.Target));
            else View.Load(World);
            Edited();
        }

        private static void QuietKeys()
        {
            Soundscape.Typing = false;
        }

        /// <summary>The picture of the land a page stands before while the land itself is not drawn (App/Calm.cs), or null.</summary>
        public Texture Held { get; set; }
        /// <summary>Set by who holds the land as a picture under a page: gives the camera back as it was.</summary>
        public System.Action LetGoHeld { get; set; }

        /// <summary>Open, run and close pages. True while the keys and the pointer are a page's.</summary>
        private bool RunPage(Keyboard keys, Mouse mouse)
        {
            // A browser fills the screen on F11 by itself; asked by the game too, it refuses, and that ends the game.
            if (!WebPage.InBrowser && keys != null && keys.f11Key.wasPressedThisFrame) Screen.fullScreen = !Screen.fullScreen;
            if (page == null)
            {
                if (keys == null || Moving || sleeping >= 0f || Quiet) return false;
                if (Adventure != null && EscapePage != null && keys.escapeKey.wasPressedThisFrame) OpenPage(EscapePage);
                else if (StudioPages.Map != null && keys.mKey.wasPressedThisFrame) OpenPage(StudioPages.Map, Key.M);
                else if (StudioPages.BrushMaker != null && Walker == null && !Visiting && keys.bKey.wasPressedThisFrame)
                    OpenPage(StudioPages.BrushMaker, Key.B);
                else if (StudioPages.Adventure != null && Walker == null && !Visiting && keys.jKey.wasPressedThisFrame)
                    OpenPage(StudioPages.Adventure, Key.J);
                else if (StudioPages.Cards != null && Walker == null && !Visiting && keys.gKey.wasPressedThisFrame)
                    OpenPage(StudioPages.Cards, Key.G);
                return page != null;
            }
            bool leave = keys != null && !(page is IStandingPage) && (keys.escapeKey.wasPressedThisFrame || !page.Typing && pageKey != Key.None && keys[pageKey].wasPressedThisFrame);
            IStudioPage open = page;
            // A page may close itself on the way, by starting an adventure.
            if (leave || !page.Tick(keys, mouse) && page == open) ShutPage();
            else Soundscape.Typing = page != null && page.Typing;
            // This frame's keys were the page's, also the one that closed it.
            return true;
        }

        private void OpenPage(Func<IStudioPage> from, Key key = Key.None)
        {
            brush.End();
            ring.Hide();
            aim = null;
            pageKey = key;
            page = from();
            if (page == null) return;
            Hold(false);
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
            if (Walker != null) Hold(true);
        }

        private bool DrawPage()
        {
            if (page == null) return false;
            if (page is IStandingPage)
            {
                page.Draw();
                return true;
            }
            // Drawn here and not in an OnGUI of its own: which of two comes first is not certain, and it once hid the pages.
            if (Held != null && Event.current.type == EventType.Repaint)
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Held, ScaleMode.StretchToFill, false);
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
            if (StudioPages.Map != null) all.Add(("Map  M", () => OpenPage(StudioPages.Map, Key.M)));
            if (Visiting) return all;
            if (StudioPages.BrushMaker != null) all.Add(("Brushes  B", () => OpenPage(StudioPages.BrushMaker, Key.B)));
            if (StudioPages.Adventure != null) all.Add(("Adventure  J", () => OpenPage(StudioPages.Adventure, Key.J)));
            if (StudioPages.Cards != null) all.Add(("Cards  G", () => OpenPage(StudioPages.Cards, Key.G)));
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
            Ui.Edge(new Rect(0f, 0f, Screen.width, Small * 7f), true, .55f);
            for (int i = 0; i < all.Count; i++) Ui.Word(ButtonAt(i, all.Count), all[i].words, Small * 1.35f, false);
        }
    }
}
