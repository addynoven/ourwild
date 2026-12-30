using System;
using System.Collections.Generic;

namespace Wildbrush.World
{
    public struct PageRect
    {
        public float X, Y, W, H;

        public PageRect(float x, float y, float w, float h)
        {
            X = x;
            Y = y;
            W = w;
            H = h;
        }

        public bool Has(float x, float y) => x >= X && y >= Y && x < X + W && y < Y + H;
    }

    /// <summary>
    /// Where everything on the map page stands, in screen pixels from the top left: the sheet in the middle,
    /// the pencils in small paintings along its edges, a few words. Drawn for 1280 by 720 and scaled.
    /// </summary>
    public sealed class MapLayout
    {
        /// <summary>The words are set this much larger than the sheet's own measure, to be read at 720p.</summary>
        public const float Lettering = 1.3f;

        /// <summary>One unit of the drawing: a pixel of a screen 720 high.</summary>
        public float Unit;
        public PageRect Sheet;
        public readonly List<(MapTool tool, string words, string key, PageRect at)> Tools = new List<(MapTool, string, string, PageRect)>();
        public PageRect Undo, Redo, NewWorld, Explore, Message;

        public static MapLayout Of(float width, float height, bool walking, bool touch = false)
        {
            // For fingers the pencils stand four deep in three rows, so that all is drawn much larger.
            int columns = touch ? 3 : 2;
            float step = touch ? 74f : 82f;
            var page = new MapLayout { Unit = touch ? Math.Min(height / 400f, width / 860f) : Math.Min(height / 720f, width / 1180f) };
            float u = page.Unit, side = walking ? 40f * u : (touch ? 232f : 200f) * u;
            float high = Math.Min(height - (walking ? 56f : 20f) * u, (width - 2f * side) * .92f);
            float wide = high / .92f;
            page.Sheet = new PageRect((width - wide) * .5f, (height - high) * .5f, wide, high);
            page.Message = new PageRect(page.Sheet.X, page.Sheet.Y + high - 62f * u, wide, 34f * u);
            if (walking) return page;

            float left = page.Sheet.X - (touch ? 228f : 176f) * u, top = height * .5f - (touch ? 188f : 282f) * u;
            var draw = new (MapTool, string, string)[]
            {
                (MapTool.Woods, "Woods", "1"), (MapTool.Meadow, "Meadow", "2"), (MapTool.Lake, "Lake", "3"),
                (MapTool.River, "River", "4"), (MapTool.Hill, "Hill", "5"), (MapTool.Mountain, "Mountain", "6"),
                (MapTool.Sea, "Sea", "7"), (MapTool.Sand, "Sand", "8"), (MapTool.Rock, "Rock", "9"),
                (MapTool.Open, "Eraser", "E"), (MapTool.Hand, "Hand", "0")
            };
            for (int i = 0; i < draw.Length; i++)
                page.Tools.Add((draw[i].Item1, draw[i].Item2, draw[i].Item3,
                    new PageRect(left + (i % columns) * step * u, top + i / columns * 94f * u, (touch ? 72f : 76f) * u, 88f * u)));

            float right = page.Sheet.X + wide + 20f * u;
            var place = new (MapTool, string)[]
                { (MapTool.Cabin, "Cabin"), (MapTool.Lighthouse, "Lighthouse"), (MapTool.Pier, "Pier"), (MapTool.Boat, "Boat") };
            for (int i = 0; i < place.Length; i++)
                page.Tools.Add((place[i].Item1, place[i].Item2, "", new PageRect(right + (i % 2) * 82f * u, top + i / 2 * 94f * u, 76f * u, 88f * u)));

            float y = top + (touch ? 188f : 214f) * u;
            if (touch)
            {
                page.Undo = new PageRect(right, y, 76f * u, 48f * u);
                page.Redo = new PageRect(right + 82f * u, y, 76f * u, 48f * u);
                page.NewWorld = new PageRect(right, y + 60f * u, 158f * u, 52f * u);
                page.Explore = new PageRect(right, y + 122f * u, 158f * u, 56f * u);
                return page;
            }
            page.Undo = new PageRect(right, y, 76f * u, 34f * u);
            page.Redo = new PageRect(right + 82f * u, y, 76f * u, 34f * u);
            page.NewWorld = new PageRect(right, y + 70f * u, 158f * u, 44f * u);
            page.Explore = new PageRect(right, y + 130f * u, 158f * u, 48f * u);
            return page;
        }

        /// <summary>A point of the screen on a sheet painted <paramref name="sheetWidth"/> pixels wide.</summary>
        public void OnSheet(float x, float y, int sheetWidth, out float sx, out float sy)
        {
            float k = sheetWidth / Sheet.W;
            sx = (x - Sheet.X) * k;
            sy = (y - Sheet.Y) * k;
        }
    }
}
