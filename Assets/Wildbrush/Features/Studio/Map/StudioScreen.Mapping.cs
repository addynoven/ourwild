using System.Collections.Generic;
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    /// <summary>One place to show on the map held while walking: its drawing and its name.</summary>
    public struct MapMark
    {
        public float X, Z;
        public string Name;
        public Texture Picture;
        /// <summary>Only guessed at: drawn pale.</summary>
        public bool Faint;
    }

    /// <summary>The map page worked by a script, for pictures and timings: what the pointer would do.</summary>
    public sealed partial class StudioScreen
    {
        private MapPage Map => page as MapPage;

        /// <summary>Asked each time the map is opened on foot; set by a game that has places to show, else null.</summary>
        public System.Func<IReadOnlyList<MapMark>> MapMarks { get; set; }

        public bool PictureMap()
        {
            ShutPage();
            OpenPage(StudioPages.Map, UnityEngine.InputSystem.Key.M);
            return Map != null;
        }

        /// <summary>True while the sheet is still being painted.</summary>
        public bool MapBusy => Map != null && Map.Painting;

        /// <summary>One stroke, or one thing set down, through the metres given.</summary>
        public void PictureStroke(MapTool tool, IReadOnlyList<Vector2> metres) => Map?.Script(tool, metres);

        /// <summary>The "New world" leaf with these words in its line.</summary>
        public void PictureNewWorld(string said) => Map?.ScriptLeaf(said);

        /// <summary>Press "Make it".</summary>
        public void PictureMake() => Map?.ScriptMake();

        /// <summary>The share of a world being made, or -1.</summary>
        public float MapMaking => Map != null ? Map.Made : -1f;
    }

    internal sealed partial class MapPage
    {
        public bool Painting => sheet.Painter.Busy || sheet.Stale;
        public float Made => building != null ? built : -1f;

        public void Script(MapTool tool, IReadOnlyList<Vector2> metres)
        {
            Take(tool);
            desk.Press(metres[0].x, metres[0].y);
            for (int i = 1; i < metres.Count; i++) desk.Drag(metres[i].x, metres[i].y);
            Vector2 end = metres[metres.Count - 1];
            desk.Release(end.x, end.y);
            if (desk.Said != null) Debug.Log($"map: {tool}: {desk.Said}");
            sheet.Painter.NamesDue();
            Take(MapTool.Hand);
        }

        public void ScriptLeaf(string line)
        {
            Choose();
            words = line;
        }

        public void ScriptMake() => Make(Maker.FromWords(words, out understood));
    }
}
