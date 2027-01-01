// Walking in an adventure. The picture stays clear: a round button says what E would do, and only then;
// the held tool opens a small strip; creeping, and bag, map and book, stand behind one button each. Every
// button types the key the computer has, so the parts know nothing of fingers.
#if !UNITY_WEBGL || UNITY_EDITOR
using UnityEngine;
using InputKey = UnityEngine.InputSystem.Key;

namespace Wildbrush.Studio
{
    public sealed partial class TouchOverlay
    {
        private bool strip, books, creeping;

        /// <summary>Close what hangs open; a mode has changed.</summary>
        private void Shut()
        {
            strip = books = false;
            if (creeping) Creep(false);
        }

        private void Creep(bool on)
        {
            creeping = on;
            if (on) studio.KeyDown(InputKey.C);
            else studio.KeyUp(InputKey.C);
            // Half as fast is the walker's own business, and it listens to the fingers.
            studio.Touch(on ? "sink 1" : "sink 0");
        }

        private Key Holding(Rect at, string words, InputKey key)
        {
            Key button = Add(at, words, null);
            button.Down = () => studio.KeyDown(key);
            button.Up = () => studio.KeyUp(key);
            return button;
        }

        private Key Round(Rect at, string words, System.Action tap)
        {
            Key button = Add(at, words, tap);
            button.Round = true;
            return button;
        }

        /// <summary>Like menu and jump: unseen while one only walks, and the first tap shows them.</summary>
        private Key Quiet(Key key, bool stays)
        {
            key.Alpha = stays ? 1f : seen;
            key.Shut = !stays && !state.shown;
            return key;
        }

        private void Thumbs()
        {
            if (state.act.Length > 0)
            {
                // Held for as long as the finger is, like E itself.
                Key use = Holding(TouchMath.Use(safe), state.act, InputKey.E);
                use.Round = true;
            }
            else if (AdventureThumbs.Line)
            {
                Key draw = Holding(TouchMath.Use(safe), "Draw in", InputKey.E);
                draw.Round = true;
            }

            // The tool strip and the book list open where the small words and the held tool stand.
            int extra = 0;
            if (strip || books) { }
            else if (AdventureThumbs.Line)
            {
                Add(TouchMath.Extra(safe, extra++), "Stop", () => studio.KeyTap(InputKey.Escape));
                Add(TouchMath.Extra(safe, extra++), "Put back", () => studio.KeyTap(InputKey.F));
            }
            else if (AdventureThumbs.Boat == "Draw in") Add(TouchMath.Extra(safe, extra++), "Stop", () => studio.KeyTap(InputKey.Escape));
            else if (AdventureThumbs.Rod) Add(TouchMath.Extra(safe, extra++), "Bait", () => studio.KeyTap(InputKey.B));
            if (AdventureThumbs.Car && !strip && !books) Add(TouchMath.Extra(safe, extra++), "View", () => studio.KeyTap(InputKey.V));
            if (state.seeds && !strip && !books) Add(TouchMath.Extra(safe, extra), "Other seed", studio.WheelNotch);

            // In a boat with the rod, its button stands where Creep does; there is nothing to creep in.
            if (AdventureThumbs.Boat != null)
            {
                if (creeping) Creep(false);
                Holding(TouchMath.Boat(safe), AdventureThumbs.Boat, AdventureThumbs.BoatKey).Round = true;
            }
            else
            {
                Key creep = Quiet(Round(TouchMath.Creep(safe), "Creep", () => Creep(!creeping)), creeping);
                creep.Gold = creeping;
            }

            if (AdventureThumbs.Tools.Count > 0 && !books)
            {
                Key held = Round(TouchMath.Held(safe), AdventureThumbs.Held != null ? "" : "Tools", () => { strip = !strip; books = false; });
                Quiet(held, strip);
                held.Picture = AdventureThumbs.Held;
                held.Gold = strip;
            }
            else strip = false;
            if (strip)
                for (int i = 0; i < AdventureThumbs.Tools.Count; i++)
                {
                    (InputKey key, Texture2D icon, string name, bool inHand) = AdventureThumbs.Tools[i];
                    Key tool = Round(TouchMath.Tool(safe, i, AdventureThumbs.Tools.Count), icon != null ? "" : name, () => { studio.KeyTap(key); strip = false; });
                    tool.Picture = icon;
                    tool.Gold = inHand;
                }

            Quiet(Add(TouchMath.Books(safe), "", () => { books = !books; strip = false; }, "more", books), books).Pool = true;
            if (!books) return;
            (string words, System.Action open)[] list =
            {
                ("Bag", () => studio.KeyTap(InputKey.I)), ("Map", () => studio.Touch("map")),
                ("Book", () => studio.KeyTap(InputKey.L)), ("Plans", () => studio.KeyTap(InputKey.U))
            };
            for (int i = 0; i < list.Length; i++)
            {
                System.Action open = list[i].open;
                Round(TouchMath.Book(safe, i), list[i].words, () => { books = false; open(); }).Box = true;
            }
        }

        /// <summary>A round button (or a box of words) on a pool of dark: a picture, or words inside.</summary>
        private void DrawRound(Key key, float dip)
        {
            Color colour = key.Gold ? Ui.Gold : Ui.Cream;
            var at = new Rect(key.At.x, key.At.y + dip, key.At.width, key.At.height);
            float pool = Mathf.Max(at.width, at.height) * 1.5f;
            Ui.Pool(new Rect(at.center.x - pool / 2f, at.center.y - pool / 2f, pool, pool), .65f);
            if (!key.Box) Ui.Icon(at, "ring", new Color(colour.r, colour.g, colour.b, .75f));
            if (key.Picture != null)
            {
                float side = at.width * .62f;
                Ui.Picture(new Rect(at.center.x - side / 2f, at.center.y - side / 2f, side, side), key.Picture, Color.white);
            }
            if (key.Words.Length > 0)
                Ui.Label(new Rect(at.x + 6f, at.y + 4f, at.width - 12f, at.height - 8f), key.Words, key.Box ? 16f : 13f, colour);
        }
    }
}
#endif
