using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    /// <summary>
    /// The map page (M). While painting: the sheet of the whole world with pencils round it, and what is
    /// drawn on it is drawn in the world. While walking, or visiting: the map held in the hands, only the
    /// walked parts in colour. The drawing is <see cref="MapPainter"/>'s and what the pointer does
    /// <see cref="MapDesk"/>'s; this only shows them.
    /// </summary>
    internal sealed partial class MapPage : IStudioPage, IMapHost, ITouchTyping, IWorldChooser
    {
        /// <summary>Set by the world maker's join; null shows no "New world".</summary>
        public static IMapMaker Maker;

        private const float WorkPerFrame = 7f, UploadEvery = .06f, ClickSlack = 6f;

        /// <summary>A painted sheet, kept while the page is shut so that it opens at once.</summary>
        private sealed class Kept
        {
            /// <summary>The same object may become a world of another size: see <see cref="Fits"/>.</summary>
            public WorldData World;
            public bool Fits => Painter.Field.N * Painter.Field.Cell == World.Size;
            public MapPainter Painter;
            public readonly MapMemory Memory = new MapMemory();
            public Texture2D Texture;
            public bool Stale;
            /// <summary>An adventure's land never changes under its map: only where one has walked is looked at
            /// again. This is that, as last drawn; null for maps one draws on.</summary>
            public byte[] Walked;
        }

        private static Kept drawn, walked;

        private static readonly Color Cream = new Color32(243, 234, 217, 255), Gold = new Color32(247, 207, 139, 255),
            InkColor = new Color32(59, 51, 44, 255), WaterInk = new Color32(47, 79, 82, 255), LandInk = new Color32(74, 55, 37, 255),
            Rust = new Color32(168, 67, 47, 255), PencilColor = new Color32(124, 115, 106, 255), Halo = new Color32(241, 231, 204, 220);

        private readonly Dictionary<MapTool, Texture2D> icons = new Dictionary<MapTool, Texture2D>();
        private readonly List<Texture2D> made = new List<Texture2D>();
        private readonly List<Vector2> pencil = new List<Vector2>();
        private Texture2D dot, me;
        private Font serif, sans;
        private GUIStyle style, field, bare;
        private StudioScreen studio;
        private MapDesk desk;
        private Kept sheet;
        private MapLayout page;
        private bool held, close, down;
        private Vector2 pressed, going;
        private bool pressedName, goShown, typing, focus;
        private int renaming = -1;
        private string words = "", said;
        private float saidUntil, uploadAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Fill() => StudioPages.Map = () => new MapPage();

        public bool Typing => typing || renaming >= 0;

        string ITouchTyping.Field => renaming >= 0 ? "Name" : choosing && !large && building == null ? "Say a world" : null;
        string ITouchTyping.FieldValue => words;
        float ITouchTyping.FieldLine => renaming < 0 && choosing && !large ? WordsLine.center.y / Screen.height : 0f;

        void ITouchTyping.Typed(string line)
        {
            int longest = renaming >= 0 ? WorldData.LongestName : 120;
            words = line.Length > longest ? line.Substring(0, longest) : line;
            if (renaming >= 0) Named();
        }

        Painting IMapHost.Brush => studio.Brush;
        bool IMapHost.Visiting => studio.Visiting;
        void IMapHost.Edited() => studio.Edited();

        void IMapHost.Painted(Area area)
        {
            studio.Painted(area);
            sheet.Painter.Dirty(area);
        }

        void IMapHost.Undo()
        {
            studio.Undo();
            See();
        }

        void IMapHost.Redo()
        {
            studio.Redo();
            See();
        }

        public void Open(StudioScreen screen)
        {
            studio = screen;
            held = studio.Walker != null || studio.Visiting;
            desk = new MapDesk(this) { Walking = held };
            page = MapLayout.Of(Screen.width, Screen.height, held, StudioScreen.Touching);
            serif = Resources.Load<Font>("Fonts/Fraunces-Light");
            sans = Resources.Load<Font>("Fonts/Figtree-Medium");
            dot = Keep(Upload(MapIcons.Dot(), MapIcons.Side, MapIcons.Side));
            me = Keep(Upload(MapIcons.Walker(), MapIcons.Side, MapIcons.Side));
            if (held) walked = sheet = Ready(walked, true);
            else drawn = sheet = Ready(drawn, false);
            marks = held ? studio.MapMarks?.Invoke() : null;
        }

        /// <summary>The kept sheet with what has changed since marked to be drawn, or a new one.</summary>
        private Kept Ready(Kept kept, bool onlySeen)
        {
            WorldData world = studio.World;
            int width = Mathf.Clamp(Mathf.RoundToInt(page.Sheet.W), 480, 1280);
            if (kept != null && kept.World == world && kept.Fits && kept.Painter.Width == width && kept.Painter.Options.Handheld == StudioScreen.Touching)
            {
                sheet = kept;
                See();
                return kept;
            }
            if (kept?.Texture != null) UnityEngine.Object.Destroy(kept.Texture);
            var next = new Kept { World = world };
            // A large world is all on its sheet, looked at every two metres: a metre is less than a pixel there.
            // An adventure's valley has its own way of being looked at again, as its land stands still.
            bool valley = studio.Adventure != null && world.Big;
            var options = new MapOptions { Width = width, Names = world.Names, Lettering = MapLayout.Lettering, Handheld = StudioScreen.Touching };
            if (onlySeen) options.Seen = world.WasSeen;
            if (world.Big)
            {
                options.Half = world.Half - 16f;
                options.FieldStep = 2;
            }
            if (valley) next.Walked = (byte[])world.Seen.Clone();
            next.Painter = new MapPainter(world, options);
            // Remembering a big world means copying all of it, at every opening and shutting.
            if (!valley) next.Memory.Changed(world);
            next.Texture = new Texture2D(next.Painter.Width, next.Painter.Height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            // Paper until the first strips are painted.
            var blank = new Color32[next.Painter.Width * next.Painter.Height];
            var paper = new Color32(239, 226, 198, 255);
            for (int i = 0; i < blank.Length; i++) blank[i] = paper;
            next.Texture.SetPixels32(blank);
            next.Texture.Apply(false);
            return next;
        }

        /// <summary>Find what the world has that the sheet has not, and have it drawn.</summary>
        private void See()
        {
            // A new world or an undo may have changed the size: then the sheet is painted anew.
            if (!sheet.Fits)
            {
                pencil.Clear();
                if (held) walked = sheet = Ready(sheet, true);
                else drawn = sheet = Ready(sheet, false);
                return;
            }
            if (sheet.Walked != null)
            {
                Area walkedSince = NewlyWalked();
                if (!walkedSince.Empty) sheet.Painter.Reveal(walkedSince);
                return;
            }
            Area area = sheet.Memory.Changed(studio.World);
            if (area.Empty) return;
            if (area.MaxX - area.MinX >= sheet.Painter.Field.World.Size - 1) sheet.Painter.DirtyAll();
            else sheet.Painter.Dirty(area);
            sheet.Painter.NamesDue();
        }

        /// <summary>The squares walked since the sheet was last drawn, and remember them.</summary>
        private Area NewlyWalked()
        {
            var area = new Area();
            WorldData world = studio.World;
            for (int i = 0; i < sheet.Walked.Length; i++)
            {
                int fresh = world.Seen[i] ^ sheet.Walked[i];
                if (fresh == 0) continue;
                sheet.Walked[i] = world.Seen[i];
                for (int b = 0; b < 8; b++)
                {
                    if ((fresh & 1 << b) == 0) continue;
                    int bit = i * 8 + b;
                    float x = (bit % world.SeenSize + .5f) * WorldData.SeenCell - world.Half;
                    float z = (bit / world.SeenSize + .5f) * WorldData.SeenCell - world.Half;
                    area.Add(Area.Around(x, z, WorldData.SeenCell));
                }
            }
            return area;
        }

        public void Close()
        {
            Lift();
            // What was drawn here is already marked for the painter.
            if (sheet.Walked == null) sheet.Memory.Changed(studio.World);
            foreach (Texture2D texture in made) UnityEngine.Object.Destroy(texture);
            made.Clear();
            icons.Clear();
            GUI.FocusControl(null);
        }

        private Texture2D Keep(Texture2D texture)
        {
            made.Add(texture);
            return texture;
        }

        /// <summary>Pixels with the top row first; drawn with the picture turned over (see <see cref="Picture"/>).</summary>
        private static Texture2D Upload(byte[] rgba, int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            texture.LoadRawTextureData(rgba);
            texture.Apply(false);
            return texture;
        }

        private static void Picture(Rect at, Texture2D texture) => GUI.DrawTextureWithTexCoords(at, texture, new Rect(0f, 1f, 1f, -1f));

        private static Rect At(PageRect r) => new Rect(r.X, r.Y, r.W, r.H);

        public bool Tick(Keyboard keys, Mouse mouse)
        {
            // The world holds still behind a page, so a big sheet may take more of each frame.
            bool stale = sheet.Painter.Work(sheet.World.Big ? WorkPerFrame * 2f : WorkPerFrame);
            sheet.Stale |= stale;
            if (sheet.Stale && Time.unscaledTime >= uploadAt)
            {
                sheet.Stale = false;
                uploadAt = Time.unscaledTime + UploadEvery;
                // The painter's rows go from the top: the picture is drawn turned over.
                sheet.Texture.LoadRawTextureData(sheet.Painter.Pixels);
                sheet.Texture.Apply(false);
            }
            if (!sheet.Painter.Busy && !down) pencil.Clear();
            if (MakingTick(keys, mouse)) return !close;
            if (keys != null) Keys(keys);
            if (mouse != null) Pointer(mouse);
            return !close;
        }

        private void Keys(Keyboard keys)
        {
            if (renaming >= 0)
            {
                if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) Named();
                return;
            }
            if (!desk.CanDraw) return;
            if (keys.ctrlKey.isPressed)
            {
                if (keys.zKey.wasPressedThisFrame) desk.Undo();
                if (keys.yKey.wasPressedThisFrame) desk.Redo();
                return;
            }
            Key[] digits = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
            for (int i = 0; i < digits.Length; i++)
                if (keys[digits[i]].wasPressedThisFrame)
                    Take((MapTool)i);
            if (keys.digit0Key.wasPressedThisFrame) Take(MapTool.Hand);
            if (keys.eKey.wasPressedThisFrame) Take(MapTool.Open);
        }

        private void Take(MapTool tool)
        {
            Lift();
            desk.Tool = tool;
            goShown = false;
        }

        private bool OnMap(Vector2 at, out float x, out float z)
        {
            MapPainter p = sheet.Painter;
            page.OnSheet(at.x, at.y, p.Width, out float sx, out float sy);
            p.ToWorld(sx, sy, out x, out z);
            return sx >= p.MapX && sy >= p.MapY && sx < p.MapX + p.MapSide && sy < p.MapY + p.MapSide;
        }

        private Vector2 OnScreen(float sheetX, float sheetY)
        {
            float k = page.Sheet.W / sheet.Painter.Width;
            return new Vector2(page.Sheet.X + sheetX * k, page.Sheet.Y + sheetY * k);
        }

        private void Pointer(Mouse mouse)
        {
            Vector2 p = mouse.position.ReadValue();
            var at = new Vector2(p.x, Screen.height - p.y);
            if (mouse.rightButton.wasPressedThisFrame) Take(MapTool.Hand);
            if (mouse.leftButton.wasPressedThisFrame) Press(at);
            else if (mouse.leftButton.isPressed && down) Move(at);
            if (mouse.leftButton.wasReleasedThisFrame) Release(at);
        }

        private void Press(Vector2 at)
        {
            if (renaming >= 0)
            {
                if (renameAt.Contains(at)) return;
                Named();
                return;
            }
            if (goShown && GoRect().Contains(at))
            {
                Go();
                return;
            }
            goShown = false;
            if (desk.CanDraw)
            {
                foreach ((MapTool tool, string _, string _, PageRect rect) in page.Tools)
                    if (rect.Has(at.x, at.y))
                    {
                        Take(tool);
                        return;
                    }
                if (page.Undo.Has(at.x, at.y)) desk.Undo();
                else if (page.Redo.Has(at.x, at.y)) desk.Redo();
                else if (Maker != null && page.NewWorld.Has(at.x, at.y)) Choose();
                else if (page.Explore.Has(at.x, at.y))
                {
                    studio.StepIn();
                    close = true;
                }
            }
            if (CopyRect().Contains(at) && Coded)
            {
                BrushShare.Copy(studio.World.Code);
                Say("code copied");
                return;
            }
            bool onName = !studio.Visiting && NameAt(at) >= 0;
            bool onMap = OnMap(at, out float x, out float z);
            if (!onMap && !onName) return;
            down = true;
            pressed = at;
            // A click on a name changes it; a drag from there draws.
            pressedName = onName;
            if (!pressedName) Start(at, x, z);
        }

        private void Start(Vector2 at, float x, float z)
        {
            desk.Press(x, z);
            pencil.Clear();
            if (desk.Drawing) pencil.Add(at);
        }

        private void Move(Vector2 at)
        {
            if (pressedName)
            {
                if ((at - pressed).magnitude < ClickSlack) return;
                pressedName = false;
                if (OnMap(pressed, out float px, out float pz)) Start(pressed, px, pz);
            }
            OnMap(at, out float x, out float z);
            desk.Drag(x, z);
            if ((desk.Drawing || desk.Holding) && (pencil.Count == 0 || (at - pencil[pencil.Count - 1]).magnitude > 3f)) pencil.Add(at);
        }

        private void Release(Vector2 at)
        {
            if (!down) return;
            down = false;
            if (pressedName)
            {
                pressedName = false;
                renaming = NameAt(pressed);
                if (renaming >= 0)
                {
                    words = studio.World.Names[renaming].Text;
                    focus = true;
                }
                return;
            }
            bool drew = desk.Drawing, moved = (at - pressed).magnitude >= ClickSlack;
            OnMap(at, out float x, out float z);
            desk.Release(x, z);
            if (desk.Said != null) Say(desk.Said);
            if (drew || desk.Holding)
            {
                sheet.Painter.NamesDue();
                return;
            }
            // A click on open ground with nothing in hand: would one like to go there?
            if (!moved && studio.May(Wildbrush.Explore.Power.MapTravel) && (desk.Tool == MapTool.Hand || !desk.CanDraw))
            {
                goShown = true;
                going = at;
            }
            else if (!MapStroke.Paints(desk.Tool)) sheet.Painter.NamesDue();
        }

        /// <summary>End what the pointer holds.</summary>
        private void Lift()
        {
            if (desk != null && desk.Drawing) desk.Release(0f, 0f);
            down = false;
        }

        private void Go()
        {
            if (!OnMap(going, out float x, out float z)) return;
            studio.World.Left = desk.GoThere(x, z, studio.World.Left?.Yaw ?? 0f);
            studio.StepIn();
            close = true;
        }

        private Rect GoRect()
        {
            float grow = StudioScreen.Touching ? 1.5f : 1f, u = page.Unit * grow;
            return new Rect(going.x - 55f * u, going.y - 46f * u, 110f * u, 32f * u);
        }

        private Rect CopyRect() => new Rect(page.Sheet.X + page.Sheet.W * .56f, page.Sheet.Y + page.Sheet.H - 24f * page.Unit, page.Sheet.W * .42f, 22f * page.Unit);

        private void Named()
        {
            if (desk.Rename(renaming, words))
            {
                sheet.Painter.NamesDue();
                drawn?.Painter.NamesDue();
                walked?.Painter.NamesDue();
            }
            renaming = -1;
            GUI.FocusControl(null);
        }

        private void Say(string what)
        {
            said = what;
            saidUntil = Time.unscaledTime + 3f;
        }

        /// <summary>The name whose words lie under the pointer, or -1.</summary>
        private int NameAt(Vector2 at)
        {
            float k = page.Sheet.W / sheet.Painter.Width;
            foreach (MapLabel label in sheet.Painter.Labels)
            {
                if (label.Name < 0) continue;
                float tall = label.Size * k, wide = label.Width * k;
                if (label.Path != null)
                {
                    for (int i = 0; i < label.Path.Length; i += 2)
                        if ((at - OnScreen(label.Path[i], label.Path[i + 1])).magnitude < tall)
                            return label.Name;
                    continue;
                }
                Vector2 off = at - OnScreen(label.X, label.Y);
                Vector2 local = Quaternion.Euler(0f, 0f, -label.Angle) * off;
                if (Mathf.Abs(local.x) < wide * .5f && Mathf.Abs(local.y) < tall * .7f) return label.Name;
            }
            return -1;
        }

        public void Draw()
        {
            if (style == null)
                style = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow,
                    padding = new RectOffset(), margin = new RectOffset()
                };
            float u = page.Unit;
            Rect paper = At(page.Sheet);
            GUI.color = new Color(0f, 0f, 0f, .3f);
            GUI.DrawTexture(new Rect(paper.x + 5f * u, paper.y + 8f * u, paper.width, paper.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            Picture(paper, sheet.Texture);
            // Words are not measured or drawn twice a frame.
            if (Event.current.type == EventType.Repaint)
            {
                foreach (MapLabel label in sheet.Painter.Labels)
                    if (label.Name != renaming || renaming < 0)
                        Letter(label);
                PencilLine();
                Places();
                Me();
            }
            if (desk.CanDraw) Tools();
            Code();
            Renaming();
            if (goShown) Choice(GoRect(), "Go there", true);
            if (said != null && Time.unscaledTime < saidUntil) Words(At(page.Message), said, sans, 17f * u, InkColor, true);
            MakingDraw();
        }

        private void Words(Rect at, string what, Font font, float size, Color colour, bool halo)
        {
            style.font = font != null ? font : GUI.skin.font;
            style.fontSize = Mathf.Max(8, Mathf.RoundToInt(size));
            if (halo)
            {
                style.normal.textColor = colour == Cream || colour == Gold ? new Color(0f, 0f, 0f, .55f) : Halo;
                for (int i = -1; i <= 1; i += 2)
                {
                    GUI.Label(new Rect(at.x + i, at.y + 1f, at.width, at.height), what, style);
                    GUI.Label(new Rect(at.x + i, at.y - 1f, at.width, at.height), what, style);
                }
            }
            style.normal.textColor = colour;
            GUI.Label(at, what, style);
        }

        /// <summary>Words to press; a stroke of gold lies behind the one that is chosen or wanted.</summary>
        private void Choice(Rect at, string what, bool marked) => Ui.Word(at, what, at.height * .5f, marked);

        /// <summary>The kit's icon for each of the map's tools.</summary>
        private static string IconOf(MapTool tool) => tool == MapTool.Hill ? "hills" : tool == MapTool.Rock ? "barerock"
            : tool == MapTool.Open ? "erase" : tool.ToString().ToLowerInvariant();

        private void Tools()
        {
            float u = page.Unit;
            foreach ((MapTool tool, string name, string key, PageRect r) in page.Tools)
            {
                bool chosen = desk.Tool == tool;
                Color colour = chosen ? Gold : Cream;
                if (chosen) Ui.Icon(new Rect(r.X + 8f * u, r.Y, 62f * u, 62f * u), "ring", Gold);
                Ui.Icon(new Rect(r.X + 20f * u, r.Y + 12f * u, 38f * u, 38f * u), IconOf(tool), colour);
                Ui.Caps(r.X + r.W / 2f, r.Y + 64f * u, name, 12f * u, colour);
                if (key.Length > 0 && !StudioScreen.Touching) Words(new Rect(r.X, r.Y, 14f * u, 16f * u), key, sans, 11f * u, Cream, true);
            }
            Choice(At(page.Undo), "Undo", false);
            Choice(At(page.Redo), "Redo", false);
            if (Maker != null) Choice(At(page.NewWorld), "New world", false);
            Choice(At(page.Explore), "Explore", true);
        }

        /// <summary>A world with a code to share it by; an adventure's is not for sharing.</summary>
        private bool Coded => studio.World.Code.Length > 0 && studio.May(Wildbrush.Explore.Power.ShareWorld);

        private void Code()
        {
            string code = studio.World.Code;
            if (Coded) Words(CopyRect(), code + "   copy", sans, 13f * page.Unit, Rust, false);
        }

        private Rect renameAt;

        private void Renaming()
        {
            if (renaming < 0 || renaming >= studio.World.Names.Count) return;
            Vector2 at = new Vector2(page.Sheet.X + page.Sheet.W * .5f, page.Sheet.Y + page.Sheet.H * .5f);
            foreach (MapLabel label in sheet.Painter.Labels)
                if (label.Name == renaming)
                    at = OnScreen(label.X, label.Y);
            float u = page.Unit;
            renameAt = new Rect(at.x - 130f * u, at.y - 18f * u, 260f * u, 36f * u);
            Field(renameAt, "map-name", 20f * u, WorldData.LongestName);
        }

        private void Field(Rect at, string name, float size, int longest)
        {
            // On the paper a name is written on a shade of it; on the dark, on a line.
            bool dark = name != "map-name";
            if (bare == null) bare = new GUIStyle { alignment = TextAnchor.MiddleCenter };
            if (field == null) field = PaperField();
            GUIStyle line = dark ? bare : field;
            if (dark) Ui.Draw(new Rect(at.x, at.yMax - 4f, at.width, 6f), "field", Cream);
            if (dark) bare.normal.textColor = bare.focused.textColor = bare.hover.textColor = bare.active.textColor = Cream;
            field.font = serif != null ? serif : GUI.skin.font;
            field.fontSize = Mathf.RoundToInt(size);
            bare.font = field.font;
            bare.fontSize = field.fontSize;
            // With fingers the line is written from the front end's own box: a TextField here would open a second keyboard.
            if (dark && StudioScreen.Touching)
            {
                Ui.Name(at, words, size, Cream);
                return;
            }
            GUI.SetNextControlName(name);
            Color caret = GUI.skin.settings.cursorColor;
            GUI.skin.settings.cursorColor = dark ? Cream : InkColor;
            words = GUI.TextField(at, words, longest, line);
            GUI.skin.settings.cursorColor = caret;
            if (!focus) return;
            GUI.FocusControl(name);
            focus = false;
        }

        /// <summary>A line to write on, a shade darker than the paper, in ink.</summary>
        private GUIStyle PaperField()
        {
            var paper = Keep(new Texture2D(1, 1, TextureFormat.RGBA32, false));
            paper.SetPixel(0, 0, new Color32(226, 209, 172, 255));
            paper.Apply();
            var style = new GUIStyle(GUI.skin.textField) { alignment = TextAnchor.MiddleCenter };
            foreach (GUIStyleState state in new[] { style.normal, style.hover, style.focused, style.active, style.onNormal, style.onFocused })
            {
                state.background = paper;
                state.textColor = InkColor;
            }
            return style;
        }

        private void Letter(MapLabel label)
        {
            float k = page.Sheet.W / sheet.Painter.Width, size = label.Size * k;
            Font font = label.Kind == LabelKind.Title || label.Kind == LabelKind.Water || label.Kind == LabelKind.River ? serif : sans;
            Color colour = label.Faint ? PencilColor
                : label.Kind == LabelKind.Water || label.Kind == LabelKind.River ? WaterInk
                : label.Kind == LabelKind.Land ? LandInk
                : label.Kind == LabelKind.Subtitle ? Rust : InkColor;
            style.font = font != null ? font : GUI.skin.font;
            style.fontSize = Mathf.Max(8, Mathf.RoundToInt(size));
            style.fontStyle = label.Kind == LabelKind.Water || label.Kind == LabelKind.River ? FontStyle.Italic : FontStyle.Normal;
            string text = label.Caps ? label.Text.ToUpperInvariant() : label.Text;
            var widths = new float[text.Length];
            float total = 0f;
            for (int i = 0; i < text.Length; i++)
            {
                widths[i] = text[i] == ' ' ? size * .28f : style.CalcSize(new GUIContent(text[i].ToString())).x;
                if (i < text.Length - 1) widths[i] += label.Tracking * size;
                total += widths[i];
            }
            var places = new (Vector2 at, float turn)[text.Length];
            if (label.Path != null)
            {
                var path = new Vector2[label.Path.Length / 2];
                float length = 0f;
                for (int i = 0; i < path.Length; i++)
                {
                    path[i] = OnScreen(label.Path[i * 2], label.Path[i * 2 + 1]);
                    if (i > 0) length += (path[i] - path[i - 1]).magnitude;
                }
                float from = (length - total) * .5f;
                for (int i = 0; i < text.Length; i++)
                {
                    float middle = from + widths[i] * .5f;
                    Vector2 way = On(path, middle + size) - On(path, middle - size);
                    places[i] = (On(path, middle), Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg);
                    from += widths[i];
                }
            }
            else
            {
                float a = label.Angle * Mathf.Deg2Rad, along = label.Left ? 0f : -total * .5f;
                Vector2 middle = OnScreen(label.X, label.Y), way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                for (int i = 0; i < text.Length; i++)
                {
                    places[i] = (middle + way * (along + widths[i] * .5f), label.Angle);
                    along += widths[i];
                }
            }
            bool halo = label.Kind == LabelKind.Water || label.Kind == LabelKind.River || label.Kind == LabelKind.Land || text.Length == 1;
            Matrix4x4 was = GUI.matrix;
            for (int pass = halo ? 0 : 1; pass < 2; pass++)
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == ' ') continue;
                (Vector2 at, float turn) = places[i];
                if (turn != 0f) GUIUtility.RotateAroundPivot(turn, at);
                var box = new Rect(at.x - size, at.y - size, size * 2f, size * 2f);
                string letter = text[i].ToString();
                if (pass == 0)
                {
                    style.normal.textColor = Halo;
                    GUI.Label(new Rect(box.x - 1.5f, box.y, box.width, box.height), letter, style);
                    GUI.Label(new Rect(box.x + 1.5f, box.y, box.width, box.height), letter, style);
                    GUI.Label(new Rect(box.x, box.y - 1.5f, box.width, box.height), letter, style);
                    GUI.Label(new Rect(box.x, box.y + 1.5f, box.width, box.height), letter, style);
                }
                else
                {
                    style.normal.textColor = colour;
                    GUI.Label(box, letter, style);
                }
                GUI.matrix = was;
            }
            style.fontStyle = FontStyle.Normal;
        }

        private static Vector2 On(Vector2[] path, float far)
        {
            int i = 0;
            for (; i < path.Length - 2; i++)
            {
                float step = (path[i + 1] - path[i]).magnitude;
                if (far <= step) break;
                far -= step;
            }
            Vector2 way = path[i + 1] - path[i];
            return path[i] + way * (far / Mathf.Max(1e-3f, way.magnitude));
        }

        /// <summary>The pencil is under the pointer at once; the paint follows.</summary>
        private void PencilLine()
        {
            if (pencil.Count == 0) return;
            float thick = 5f * page.Unit;
            GUI.color = new Color(1f, 1f, 1f, .75f);
            for (int i = 0; i < pencil.Count; i++)
            {
                Vector2 from = pencil[Mathf.Max(0, i - 1)], to = pencil[i];
                int steps = Mathf.Max(1, Mathf.CeilToInt((to - from).magnitude / (thick * .6f)));
                for (int s = 1; s <= steps; s++)
                {
                    Vector2 p = Vector2.Lerp(from, to, s / (float)steps);
                    Picture(new Rect(p.x - thick * .5f, p.y - thick * .5f, thick, thick), dot);
                }
            }
            GUI.color = Color.white;
        }

        private IReadOnlyList<MapMark> marks;

        /// <summary>The places the adventure has to show (<see cref="StudioScreen.MapMarks"/>).</summary>
        private void Places()
        {
            if (marks == null) return;
            float u = page.Unit, side = 26f * u;
            foreach (MapMark mark in marks)
            {
                sheet.Painter.ToPixel(mark.X, mark.Z, out float x, out float y);
                if (x < sheet.Painter.MapX || y < sheet.Painter.MapY || x > sheet.Painter.MapX + sheet.Painter.MapSide ||
                    y > sheet.Painter.MapY + sheet.Painter.MapSide) continue;
                Vector2 at = OnScreen(x, y);
                GUI.color = new Color(1f, 1f, 1f, mark.Faint ? .45f : 1f);
                if (mark.Picture != null) GUI.DrawTexture(new Rect(at.x - side * .5f, at.y - side * .5f, side, side), mark.Picture);
                GUI.color = Color.white;
                Words(new Rect(at.x - 80f * u, at.y + side * .34f, 160f * u, 18f * u), mark.Name, sans, 12f * u,
                    mark.Faint ? PencilColor : InkColor, true);
            }
        }

        /// <summary>You are here: a dot of the brush, pointing the way you face.</summary>
        private void Me()
        {
            if (studio.Walker == null) return;
            Vector3 position = studio.Walker.Position;
            sheet.Painter.ToPixel(position.x, position.z, out float x, out float y);
            Vector2 at = OnScreen(x, y);
            float side = 34f * page.Unit;
            Matrix4x4 was = GUI.matrix;
            GUIUtility.RotateAroundPivot(studio.Walker.Yaw, at);
            Picture(new Rect(at.x - side * .5f, at.y - side * .5f, side, side), me);
            GUI.matrix = was;
        }
    }
}
