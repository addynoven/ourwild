// The one place the menus and buttons are drawn: thin icons straight on the world, names in Fraunces, small
// words in spaced Figtree capitals, gold only for what is chosen. The pieces are ours (tools/ui/make.py)
// and lie in Resources/Ui as plain PNG and JPEG bytes. Nothing here uses Unity's grey skin.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    internal static class Ui
    {
        public static readonly Color Cream = new Color32(255, 246, 228, 255), Gold = new Color32(247, 207, 139, 255),
            Night = new Color32(11, 16, 41, 255), Ink = Cream, Ground = new Color32(11, 16, 41, 236);

        private static readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<(string, int), float[]> widths = new Dictionary<(string, int), float[]>();
        private static readonly GUIContent one = new GUIContent();
        private static GUIStyle words, names, typing;
        private static Font sans, serif;
        private static int calm = -1;

        /// <summary>How strongly everything now drawn shows: pages fade with it.</summary>
        public static float Alpha = 1f;

        /// <summary>The player has asked their phone to move nothing.</summary>
        public static bool Still
        {
            get
            {
                if (calm >= 0) return calm == 1;
                calm = 0;
#if UNITY_ANDROID && !UNITY_EDITOR
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using AndroidJavaObject resolver = activity.Call<AndroidJavaObject>("getContentResolver");
                using var settings = new AndroidJavaClass("android.provider.Settings$Global");
                if (settings.CallStatic<float>("getFloat", resolver, "animator_duration_scale", 1f) == 0f) calm = 1;
#endif
                return calm == 1;
            }
        }

        /// <summary>A share of an appearing, 0 to 1, after this many seconds of the wanted length.</summary>
        public static float Come(float since, float length) => Still ? 1f : Mathf.Clamp01(since / length);

        public static Texture2D Picture(string name)
        {
            if (pictures.TryGetValue(name, out Texture2D had) && had != null) return had;
            var bytes = Resources.Load<TextAsset>("Ui/" + name);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            if (bytes != null) texture.LoadImage(bytes.bytes, true);
            return pictures[name] = texture;
        }

        private static bool Painting => Event.current.type == EventType.Repaint;

        private static Color Shown(Color colour) => new Color(colour.r, colour.g, colour.b, colour.a * Alpha);

        public static void Draw(Rect at, string name, Color colour)
        {
            if (!Painting) return;
            GUI.color = Shown(colour);
            GUI.DrawTexture(at, Picture(name));
            GUI.color = Color.white;
        }

        /// <summary>A piece with its own soft shadow, so it reads on snow and on a bright sky.</summary>
        public static void Icon(Rect at, string name, Color colour)
        {
            var under = new Color(Night.r, Night.g, Night.b, .65f * colour.a);
            float off = Mathf.Max(.6f, at.width / 40f);
            Draw(new Rect(at.x + off, at.y + off * 1.5f, at.width, at.height), name, under);
            Draw(at, name, colour);
        }

        public static void Fill(Rect at, Color colour) => Picture(at, Texture2D.whiteTexture, colour);

        public static void Picture(Rect at, Texture picture, Color colour)
        {
            if (!Painting || picture == null) return;
            GUI.color = Shown(colour);
            GUI.DrawTexture(at, picture, ScaleMode.StretchToFill);
            GUI.color = Color.white;
        }

        /// <summary>The soft dark at an edge of the screen: solid at the bottom of <paramref name="at"/>, or at
        /// its top.</summary>
        public static void Edge(Rect at, bool top, float strength)
        {
            if (!Painting) return;
            GUI.color = Shown(new Color(Night.r, Night.g, Night.b, strength));
            GUI.DrawTextureWithTexCoords(at, Picture("fade"), top ? new Rect(0f, 1f, 1f, -1f) : new Rect(0f, 0f, 1f, 1f));
            GUI.color = Color.white;
        }

        /// <summary>A round pool of dark under a lone icon.</summary>
        public static void Pool(Rect at, float strength)
        {
            if (!Painting) return;
            GUI.color = Color.white;
            GUI.DrawTexture(at, Picture("pool"), ScaleMode.StretchToFill, true, 0f, Shown(new Color(Night.r, Night.g, Night.b, strength)), 0f, 0f);
        }

        private static GUIStyle Style(bool isName, float size, TextAnchor align)
        {
            if (words == null)
            {
                sans = Resources.Load<Font>("Fonts/Figtree-Medium");
                serif = Resources.Load<Font>("Fonts/Fraunces-Light");
                words = new GUIStyle { wordWrap = true, clipping = TextClipping.Overflow };
                names = new GUIStyle { wordWrap = false, clipping = TextClipping.Overflow };
            }
            GUIStyle style = isName ? names : words;
            style.font = isName ? serif : sans;
            style.fontSize = Mathf.Max(8, Mathf.RoundToInt(size));
            style.alignment = align;
            return style;
        }

        private static void Put(GUIStyle style, Rect at, string what, Color colour, bool shadow)
        {
            if (!Painting) return;
            GUI.color = Color.white;
            if (shadow)
            {
                float off = Mathf.Max(1f, style.fontSize / 18f);
                style.normal.textColor = Shown(new Color(Night.r, Night.g, Night.b, .7f * colour.a));
                GUI.Label(new Rect(at.x + off * .5f, at.y + off, at.width, at.height), what, style);
            }
            style.normal.textColor = Shown(colour);
            GUI.Label(at, what, style);
        }

        /// <summary>Running text.</summary>
        public static void Label(Rect at, string what, float size, Color colour, TextAnchor align = TextAnchor.MiddleCenter, bool shadow = true) =>
            Put(Style(false, size, align), at, what, colour, shadow);

        /// <summary>A name, a list's word or a question.</summary>
        public static void Name(Rect at, string what, float size, Color colour, TextAnchor align = TextAnchor.MiddleCenter, bool shadow = true) =>
            Put(Style(true, size, align), at, what, colour, shadow);

        public static float NameWide(string what, float size)
        {
            one.text = what;
            return Style(true, size, TextAnchor.MiddleLeft).CalcSize(one).x;
        }

        /// <summary>A small label in wide-spaced capitals, centred on <paramref name="x"/> or starting there.</summary>
        public static void Caps(float x, float y, string what, float size, Color colour, bool centred = true)
        {
            if (!Painting) return;
            what = what.ToUpperInvariant();
            GUIStyle style = Style(false, size, TextAnchor.UpperLeft);
            style.wordWrap = false;
            if (!widths.TryGetValue((what, style.fontSize), out float[] each))
            {
                each = new float[what.Length];
                for (int i = 0; i < what.Length; i++)
                {
                    one.text = what[i].ToString();
                    // A space alone measures as nothing.
                    each[i] = what[i] == ' ' ? style.fontSize * .3f : style.CalcSize(one).x;
                }
                widths[(what, style.fontSize)] = each;
            }
            float space = style.fontSize * .13f, wide = -space;
            foreach (float w in each) wide += w + space;
            if (centred) x -= wide / 2f;
            for (int i = 0; i < what.Length; i++)
            {
                if (what[i] != ' ') Put(style, new Rect(x, y, each[i] + 2f, style.fontSize * 1.6f), what[i].ToString(), colour, true);
                x += each[i] + space;
            }
            style.wordWrap = true;
        }

        /// <summary>The gold stroke behind a chosen word, wiped in from the left as <paramref name="come"/>
        /// goes to 1. The word's own box is <paramref name="word"/>; the paint covers it with room all round.</summary>
        public static void Stroke(Rect word, int which, float come = 1f)
        {
            if (!Painting || come <= 0f) return;
            float wide = word.width * 1.22f + word.height, high = word.height * 1.6f;
            var at = new Rect(word.center.x - wide / 2f, word.center.y - high / 2f, wide * come, high);
            GUI.color = Shown(Gold);
            GUI.DrawTextureWithTexCoords(at, Picture("stroke" + which % 3), new Rect(0f, 0f, come, 1f));
            GUI.color = Color.white;
        }

        /// <summary>A word of a list or a button: cream on nothing, or dark on the gold stroke.</summary>
        public static void Word(Rect at, string what, float size, bool chosen, TextAnchor align = TextAnchor.MiddleCenter, float come = 1f)
        {
            float wide = NameWide(what, size), high = size * 1.3f;
            float x = align == TextAnchor.MiddleLeft ? at.x : align == TextAnchor.MiddleRight ? at.xMax - wide : at.center.x - wide / 2f;
            var box = new Rect(x, at.center.y - high / 2f, wide, high);
            if (chosen) Stroke(box, what.Length, come);
            Name(box, what, size, chosen ? Night : Cream, TextAnchor.MiddleCenter, !chosen);
        }

        /// <summary>A switch drawn by hand.</summary>
        public static void Switch(Rect at, bool on) => Icon(at, on ? "switchon" : "switchoff", on ? Gold : Cream);

        /// <summary>The world as this camera sees it, without anything drawn over it.</summary>
        public static RenderTexture Shot(Camera view, int wide)
        {
            var into = new RenderTexture(wide, Mathf.Max(1, wide * Screen.height / Screen.width), 24);
            var request = new RenderPipeline.StandardRequest { destination = into };
            if (RenderPipeline.SupportsRenderRequest(view, request)) RenderPipeline.SubmitRenderRequest(view, request);
            return into;
        }

        /// <summary>A soft copy of a still: halved until small; drawn large it is blurred.</summary>
        public static RenderTexture Soften(RenderTexture still)
        {
            RenderTexture from = still;
            while (from.width > 96)
            {
                var half = new RenderTexture(from.width / 2, Mathf.Max(1, from.height / 2), 0);
                Graphics.Blit(from, half);
                if (from != still) UnityEngine.Object.Destroy(from);
                from = half;
            }
            if (from == still) return still;
            var smooth = new RenderTexture(from.width * 3, from.height * 3, 0);
            Graphics.Blit(from, smooth);
            UnityEngine.Object.Destroy(from);
            return smooth;
        }

        // ---- for the sharing boxes ----

        /// <summary>A quiet dark ground for a box of words.</summary>
        public static void Panel(Rect at, Color colour, float radius = 14f)
        {
            if (!Painting) return;
            GUI.color = Color.white;
            GUI.DrawTexture(at, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Shown(colour), 0f, radius);
        }

        /// <summary>A button of IMGUI's own events. True when pressed.</summary>
        public static bool Button(Rect at, string what, float size = 18f, bool gold = false)
        {
            Word(at, what, size, gold);
            return GUI.Button(at, GUIContent.none, GUIStyle.none);
        }

        /// <summary>A line to write on; touching it brings the phone's keyboard.</summary>
        public static string Field(Rect at, string text, int most, float size = 18f)
        {
            Draw(new Rect(at.x, at.yMax - 6f, at.width, 6f), "field", Cream);
            Style(true, size, TextAnchor.MiddleLeft);
            if (typing == null) typing = new GUIStyle { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
            typing.font = serif;
            typing.fontSize = Mathf.RoundToInt(size);
            typing.normal.textColor = typing.focused.textColor = typing.hover.textColor = typing.active.textColor = Cream;
            return GUI.TextField(at, text, most, typing);
        }
    }
}
