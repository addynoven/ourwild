using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery.Paint;
using Wildbrush.World;
using Canvas = Wildbrush.Scenery.Paint.Canvas;

namespace Wildbrush.Studio
{
    /// <summary>One quiet row of small icons along the bottom, drawn in code.</summary>
    internal sealed class Toolbar
    {
        private static readonly IReadOnlyList<Tool> Tools = Tool.Bar;
        private readonly Texture2D[] icons = new Texture2D[Tools.Count];
        private readonly Texture2D plate;
        private GUIStyle label;

        public Toolbar()
        {
            for (int i = 0; i < Tools.Count; i++) icons[i] = Icon(Tools[i]);
            var disc = new Canvas(64, 64);
            disc.Ellipse(32, 32, 31, 31, 0, Color.white);
            plate = Texture(disc);
        }

        private static float Size => Mathf.Max(30f, Screen.height / 24f);

        /// <summary>Icon rectangles in screen coordinates with y from the top, as OnGUI wants them.</summary>
        private static Rect Place(int i)
        {
            float size = Size, gap = size * .25f, width = Tools.Count * size + (Tools.Count - 1) * gap;
            return new Rect((Screen.width - width) / 2 + i * (size + gap), Screen.height - size * 2.1f, size, size);
        }

        /// <summary>The middle of a tool's icon, y from the bottom.</summary>
        public static Vector2 Centre(Tool tool)
        {
            int i = 0;
            while (i < Tools.Count - 1 && Tools[i] != tool) i++;
            Rect at = Place(i);
            return new Vector2(at.center.x, Screen.height - at.center.y);
        }

        /// <summary>The tool under a pointer (y from the bottom), if any.</summary>
        public bool Over(Vector2 pointer, out Tool tool)
        {
            var at = new Vector2(pointer.x, Screen.height - pointer.y);
            for (int i = 0; i < Tools.Count; i++)
                if (Place(i).Contains(at))
                {
                    tool = Tools[i];
                    return true;
                }
            tool = default;
            return false;
        }

        public void Draw(Tool chosen)
        {
            int font = Mathf.Max(10, Screen.height / 90);
            if (label == null || label.fontSize != font)
                label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = font };
            for (int i = 0; i < Tools.Count; i++)
            {
                Rect at = Place(i);
                bool on = Tools[i] == chosen;
                GUI.color = on ? new Color(1f, .93f, .82f, .92f) : new Color(.08f, .09f, .2f, .42f);
                GUI.DrawTexture(at, plate);
                GUI.color = on ? new Color(.2f, .16f, .3f, 1f) : new Color(1f, .94f, .86f, .85f);
                GUI.DrawTexture(new Rect(at.x + at.width * .18f, at.y + at.height * .18f, at.width * .64f, at.height * .64f), icons[i]);
                GUI.color = new Color(1f, .94f, .86f, on ? .95f : .6f);
                GUI.Label(new Rect(at.x, at.yMax, at.width, font * 1.6f), i < Tools.Count - 1 ? (i + 1).ToString() : "E", label);
            }
            GUI.color = Color.white;
        }

        private static Texture2D Texture(Canvas canvas)
        {
            var texture = new Texture2D(canvas.Width, canvas.Height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = canvas.Mips(canvas.Width, canvas.Height, 0)[0];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, pixels[i].a); // tinted when drawn
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        private static Texture2D Icon(Tool tool)
        {
            var c = new Canvas(64, 64);
            Color w = Color.white;
            Vector2 V(float x, float y) => new Vector2(x, y);
            string icon = tool.Kind == ToolKind.Grow ? tool.Recipe.Icon : tool.Kind.ToString().ToLowerInvariant();
            switch (icon)
            {
                case "hills":
                    c.Polygon(new[] { V(2, 52), V(22, 20), V(34, 38), V(42, 28), V(62, 52) }, w);
                    break;
                case "water":
                    for (int row = 0; row < 3; row++)
                    {
                        float y = 18 + row * 15;
                        c.Curve(V(6, y), V(18, y - 10), V(31, y), 5, w);
                        c.Curve(V(31, y), V(45, y + 10), V(58, y), 5, w);
                    }
                    break;
                case "tree":
                    c.Polygon(new[] { V(32, 3), V(45, 22), V(38, 21), V(50, 38), V(41, 37), V(55, 52), V(9, 52), V(23, 37), V(14, 38), V(26, 21), V(19, 22) }, w);
                    c.Rect(29, 50, 6, 12, w);
                    break;
                case "flower":
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * Mathf.PI * 2 / 5;
                        c.Ellipse(32 + Mathf.Sin(a) * 13, 24 - Mathf.Cos(a) * 13, 8, 8, 0, w);
                    }
                    c.Line(V(32, 38), V(32, 60), 4, w);
                    c.Curve(V(32, 56), V(16, 54), V(12, 40), 4, w);
                    break;
                case "stones":
                    c.Polygon(new[] { V(4, 52), V(10, 32), V(24, 22), V(36, 32), V(40, 52) }, w);
                    c.Polygon(new[] { V(36, 52), V(42, 38), V(54, 36), V(61, 52) }, w);
                    break;
                case "cabin":
                    c.Polygon(new[] { V(4, 32), V(32, 8), V(60, 32), V(52, 32), V(52, 56), V(38, 56), V(38, 40), V(26, 40), V(26, 56), V(12, 56), V(12, 32) }, w);
                    break;
                default:
                    c.Polygon(new[] { V(8, 42), V(34, 12), V(56, 30), V(32, 56), V(22, 56) }, w);
                    c.Line(V(12, 60), V(56, 60), 4, w);
                    break;
            }
            return Texture(c);
        }
    }
}
