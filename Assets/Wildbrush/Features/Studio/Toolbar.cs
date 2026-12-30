using System.Collections.Generic;
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    /// <summary>One quiet row of small icons along the bottom, the kit's.</summary>
    internal sealed class Toolbar
    {
        private static readonly IReadOnlyList<Tool> Tools = Tool.Bar;
        private static readonly IReadOnlyList<ThingKind> Kinds = Tool.Built;
        private static readonly IReadOnlyList<(string name, IReadOnlyList<Tool> tools)> Groups = Tool.Groups;
        /// <summary>The group whose tools are up, or -1: the one that holds the tool in hand.</summary>
        private int open = -1;
        /// <summary>Whether the small choice of things is up: only while the things tool is in hand.</summary>
        private bool choosing;

        private static float Size => Mathf.Max(30f, Screen.height / 24f);

        /// <summary>Icon rectangles in screen coordinates with y from the top, as OnGUI wants them.</summary>
        private static Rect Place(int i)
        {
            float size = Size, gap = size * .8f, width = Tools.Count * size + (Tools.Count - 1) * gap;
            return new Rect((Screen.width - width) / 2 + i * (size + gap), Screen.height - size * 1.9f, size, size);
        }

        /// <summary>The middle of a tool's icon, y from the bottom.</summary>
        public static Vector2 Centre(Tool tool)
        {
            int i = 0;
            while (i < Tools.Count - 1 && !Tools[i].SameButton(tool)) i++;
            Rect at = Place(i);
            return new Vector2(at.center.x, Screen.height - at.center.y);
        }

        /// <summary>The small choice above the things button.</summary>
        private static Rect Choice(int i)
        {
            int at = 0;
            while (at < Tools.Count - 1 && Tools[at].Kind != ToolKind.Thing) at++;
            Rect under = Place(at);
            float size = Size * .9f, gap = size * .22f;
            return new Rect(under.center.x - size * 1.5f - gap + i * (size + gap), under.y - size * 1.35f, size, size);
        }

        /// <summary>A group's button, left of the bar; nearest to it the last group.</summary>
        private static Rect Group(int g)
        {
            Rect first = Place(0);
            float size = Size * .8f;
            // Far enough apart for the word under each, also in a small window.
            float step = size * 1.9f;
            return new Rect(first.x - (Groups.Count - g) * step - Size * .5f, first.y + (first.height - size) / 2, size, size);
        }

        /// <summary>A tool of the open group, in a row above its button.</summary>
        private static Rect Member(int g, int i)
        {
            Rect under = Group(g);
            float size = under.width, gap = size * .22f, width = Groups[g].tools.Count * (size + gap) - gap;
            return new Rect(Mathf.Max(gap, under.center.x - width / 2) + i * (size + gap), Place(0).y - size * 1.5f, size, size);
        }

        /// <summary>The tool under a pointer (y from the bottom), if any.</summary>
        public bool Over(Vector2 pointer, out Tool tool)
        {
            var at = new Vector2(pointer.x, Screen.height - pointer.y);
            for (int g = 0; g < Groups.Count; g++)
            {
                for (int i = 0; g == open && i < Groups[g].tools.Count; i++)
                    if (Member(g, i).Contains(at))
                    {
                        tool = Groups[g].tools[i];
                        return true;
                    }
                if (Group(g).Contains(at))
                {
                    tool = Groups[g].tools[0];
                    return true;
                }
            }
            for (int i = 0; choosing && i < Kinds.Count; i++)
                if (Choice(i).Contains(at))
                {
                    tool = Tool.Place(Kinds[i]);
                    return true;
                }
            for (int i = 0; i < Tools.Count; i++)
                if (Place(i).Contains(at))
                {
                    tool = Tools[i];
                    return true;
                }
            tool = default;
            return false;
        }

        public static string IconName(Tool tool) => tool.Kind == ToolKind.Grow ? tool.Recipe.Icon
            : tool.Kind == ToolKind.Thing ? (tool.Thing == ThingKind.Tree ? "onetree" : tool.Thing.ToString().ToLowerInvariant())
            : tool.Kind.ToString().ToLowerInvariant();

        private static void Button(Rect at, string icon, bool on, string name)
        {
            Color colour = on ? Ui.Gold : Ui.Cream;
            float pad = at.width * .14f;
            Ui.Icon(new Rect(at.x + pad, at.y + pad, at.width - 2f * pad, at.height - 2f * pad), icon, colour);
            if (on) Ui.Icon(new Rect(at.x - pad * .5f, at.y - pad * .5f, at.width + pad, at.height + pad), "ring", Ui.Gold);
            if (name != null) Ui.Caps(at.center.x, at.yMax + at.height * .14f, name, Mathf.Max(10, Screen.height / 100), colour);
        }

        public void Draw(Tool chosen)
        {
            Ui.Edge(new Rect(0f, Screen.height - Size * 3.6f, Screen.width, Size * 3.6f), false, .8f);
            for (int i = 0; i < Tools.Count; i++)
            {
                bool on = Tools[i].SameButton(chosen);
                Tool shown = on && chosen.Kind == ToolKind.Thing ? chosen : Tools[i];
                Button(Place(i), IconName(shown), on, shown.Kind == ToolKind.Grow ? shown.Recipe.Name : StudioScreen.Plain(shown));
            }
            open = -1;
            for (int g = 0; g < Groups.Count; g++)
            {
                (string name, IReadOnlyList<Tool> tools) = Groups[g];
                for (int i = 0; i < tools.Count; i++)
                    if (tools[i] == chosen)
                        open = g;
                Button(Group(g), name, open == g, name);
                for (int i = 0; open == g && i < tools.Count; i++)
                    Button(Member(g, i), IconName(tools[i]), tools[i] == chosen, null);
            }
            choosing = chosen.Kind == ToolKind.Thing && chosen.SameButton(Tool.Place(Kinds[0]));
            for (int i = 0; choosing && i < Kinds.Count; i++)
                Button(Choice(i), IconName(Tool.Place(Kinds[i])), Kinds[i] == chosen.Thing, null);
        }
    }
}
