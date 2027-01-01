using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The choosing of a new adventure: map code, players, season, "Set out". It stands on whatever sheet it is
    /// given, on the Adventure page and on the title.
    /// </summary>
    internal sealed class NewChoice
    {
        public const float Wide = 420f, Plain = 500f;
        /// <summary>With the looks' cards under the map's size, the sheet is that much taller; a new valley has them higher up and keeps the plain size.</summary>
        public static float High => PcLook.Can ? Plain + 140f : Plain;
        /// <summary>The same in two columns, for a phone, in points: readable words do not fit one under another.</summary>
        public const float CompactWide = 600f, CompactHigh = 310f;
        public bool Compact;
        private static readonly Season[] seasons = { Season.Spring, Season.Summer, Season.Autumn, Season.Winter };

        public Season Season = Season.Autumn;
        private string look = WorldLooks.New.Id;
        /// <summary>The look the new world gets. Where none can be chosen (a browser, a phone) it is Classic.</summary>
        public string Look => PcLook.Can && !Compact ? look : WorldLooks.Classic.Id;
        /// <summary>Of a new valley the cards stand where "who you are" would.</summary>
        private Rect Cards(Rect at) => ForValley ? Box(at, 30f, 162f, 360f, 140f) : Box(at, 30f, 424f, 360f, 132f);
        public bool Typing;
        private bool country;
        /// <summary>The 4 km country was chosen. A phone is offered the valley alone.</summary>
        public bool Huge => country && !Compact;
        private Rect SizeWord(Rect at, bool big) => big ? Box(at, 170f, 386f, 230f, 34f) : Box(at, 40f, 386f, 120f, 34f);
        /// <summary>On the sheet of a new valley: no words about who plays.</summary>
        public bool ForValley;
        public string Said = "";
        private PersonRow people;
        private string typed = "";
        private bool sure;

        private static Rect Box(Rect at, float x, float y, float w, float h)
        {
            float u = Paper.Unit;
            return new Rect(at.x + x * u, at.y + y * u, w * u, h * u);
        }

        private Rect CodeLine(Rect at) => Compact ? Box(at, 20f, 76f, 260f, 44f) : Box(at, 60f, 96f, 300f, 40f);
        private Rect People(Rect at) => Compact ? Box(at, 310f, 76f, 280f, 110f) : Box(at, 0f, 178f, Wide, 106f);
        private Rect SeasonWord(Rect at, int i) => Compact ? Box(at, 10f + i * 70f, 160f, 70f, 46f) : Box(at, 30f + i * 92f, 348f, 92f, 34f);
        public Rect SetOut(Rect at) => Compact ? Box(at, 330f, 218f, 250f, 52f) : Box(at, 60f, (ForValley ? Plain : High) - 72f, 300f, 56f);
        /// <summary>For pictures by script: this look, and this map's code.</summary>
        public void Picture(string id, string code)
        {
            look = id;
            typed = code;
        }
        /// <summary>On the title under fingers, where no key closes the sheet.</summary>
        public static Rect Back(Rect at) => Box(at, 20f, 218f, 140f, 52f);

        /// <summary>A click on the sheet at <paramref name="at"/>. True when it was on "Set out".</summary>
        public bool Click(Rect at, Vector2 point)
        {
            Typing = CodeLine(at).Contains(point);
            if (!ForValley) (people ??= new PersonRow()).Click(People(at), point);
            if (!Compact)
            {
                if (SizeWord(at, false).Contains(point)) Choose(false);
                if (SizeWord(at, true).Contains(point)) Choose(true);
                if (PcLook.Can) look = LookCards.Click(Cards(at), point) ?? look;
            }
            for (int i = 0; i < seasons.Length; i++)
                if (SeasonWord(at, i).Contains(point))
                    Season = seasons[i];
            return SetOut(at).Contains(point);
        }

        /// <summary>
        /// "Set out" was pressed: the map's number and code, or false with a word about why not yet.
        /// <paramref name="kept"/>: there is an adventure this one would take the place of.
        /// </summary>
        public bool Ready(bool kept, out int number, out string code)
        {
            Typing = false;
            if (!StartRules.Read(typed, Random.Range(1, int.MaxValue), out number, out code))
            {
                Said = "That is not a map's code. Leave it empty for a surprise.";
                return false;
            }
            // There is one adventure: a new one is only begun when it is meant.
            if (kept && !sure)
            {
                sure = true;
                Said = "This takes the place of the last adventure. Press once more.";
                return false;
            }
            Said = "";
            return true;
        }

        public void Draw(Rect at)
        {
            float u = Paper.Unit;
            if (Compact)
            {
                DrawCompact(at, u);
                return;
            }
            Paper.Write(Box(at, 0f, 0f, Wide, 56f), ForValley ? "A new valley" : "New adventure", 40f, Paper.Ink, TextAnchor.MiddleCenter, true);
            Paper.Write(Box(at, 30f, 66f, 360f, 26f), "map code, empty for a surprise", 20f, Paper.Pencil);
            Rect line = CodeLine(at);
            Ui.Fill(new Rect(line.x, line.yMax, line.width, 2f * u), Typing ? Paper.Rust : Paper.Fold);
            Code(line, u);
            if (!ForValley)
            {
                Paper.Write(Box(at, 30f, 152f, 360f, 24f), "who you are", 20f, Paper.Pencil);
                (people ??= new PersonRow()).Draw(People(at));
                Paper.Write(Box(at, 10f, 290f, 400f, 22f), "friends can come along, from the menu", 16f, Paper.Pencil);
            }
            Paper.Write(Box(at, 30f, 322f, 360f, 24f), "season", 20f, Paper.Pencil);
            for (int i = 0; i < seasons.Length; i++)
                Paper.Word(SeasonWord(at, i), seasons[i].ToString().ToLowerInvariant(), 24f, seasons[i] == Season);
            Paper.Word(SetOut(at), "Set out", 34f, sure);
            Paper.Word(SizeWord(at, false), "Valley", 24f, !country);
            Paper.Word(SizeWord(at, true), "Big country \u00b7 4 km", 24f, country);
            if (PcLook.Can) LookCards.Draw(Cards(at), look);
        }

        private void Choose(bool big) => country = big;

        private void DrawCompact(Rect at, float u)
        {
            Paper.Write(Box(at, 0f, 0f, CompactWide, 40f), ForValley ? "A new valley" : "New adventure", 30f, Paper.Ink, TextAnchor.MiddleCenter, true);
            Paper.Write(Box(at, 10f, 48f, 280f, 24f), "map code, empty for a surprise", 16f, Paper.Pencil);
            Rect line = CodeLine(at);
            Ui.Fill(new Rect(line.x, line.yMax, line.width, 2f * u), Typing ? Paper.Rust : Paper.Fold);
            Code(line, u);
            Paper.Write(Box(at, 10f, 134f, 280f, 24f), "season", 16f, Paper.Pencil);
            for (int i = 0; i < seasons.Length; i++)
                Paper.Word(SeasonWord(at, i), seasons[i].ToString().ToLowerInvariant(), 18f, seasons[i] == Season);
            if (!ForValley)
            {
                Paper.Write(Box(at, 310f, 48f, 280f, 24f), "who you are", 16f, Paper.Pencil);
                (people ??= new PersonRow()).Draw(People(at));
                Paper.Write(Box(at, 300f, 190f, 300f, 24f), "friends can come, from the menu", 16f, Paper.Pencil);
            }
            Paper.Word(SetOut(at), "Set out", 30f, sure);
            Paper.Write(Box(at, 0f, 276f, CompactWide, 34f), Said, 16f, Paper.Rust);
        }

        /// <summary>The line the code is written on.</summary>
        private void Code(Rect line, float u)
        {
            if (!Typing)
            {
                Paper.Write(line, typed, 28f, Paper.Ink);
                return;
            }
            var field = new GUIStyle
            {
                font = Resources.Load<Font>("Fonts/PatrickHand-Regular"), fontSize = Mathf.RoundToInt(28f * u),
                alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Clip
            };
            field.normal.textColor = field.focused.textColor = field.hover.textColor = field.active.textColor = Paper.Ink;
            Color caret = GUI.skin.settings.cursorColor;
            GUI.skin.settings.cursorColor = Paper.Ink;
            GUI.SetNextControlName("adventure-code");
            string next = GUI.TextField(line, typed, 40, field);
            GUI.FocusControl("adventure-code");
            GUI.skin.settings.cursorColor = caret;
            if (next == typed) return;
            typed = next;
            sure = false;
            Said = "";
        }
    }

    /// <summary>An adventure's land being made, a few steps a frame, while a line of ink draws itself.</summary>
    internal sealed class LandMaking
    {
        private const float Drawn = .55f;
        /// <summary>Milliseconds of a frame for it. There are almost a thousand steps: one a frame took 16 seconds.</summary>
        private const double Share = 10;
        /// <summary>Of the line: the land's part; the rest is for loading what stands in it.</summary>
        private const float Land = .9f;

        public readonly WorldData World;
        public readonly string Code;
        private IEnumerator<float> steps;
        private float share, inked;

        public LandMaking(int number, string code, bool huge = false)
        {
            Code = code;
            World = huge
                ? new WorldData(AdventureMaker.Fold(number), WorldData.HugeSize, WorldPlans.Lands)
                : new WorldData(AdventureMaker.Fold(number), WorldData.BigSize);
            steps = Steps(number, World).GetEnumerator();
        }

        private LandMaking(int seed)
        {
            steps = BigMaker.Planning(seed).GetEnumerator();
        }

        /// <summary>
        /// Before going on with a kept 4 km land: its plan, under the same line. Null when there is nothing to
        /// wait for. It makes no <see cref="World"/>: the kept one is read when this is done.
        /// </summary>
        public static LandMaking GoingOn(string path) =>
            WorldStore.PlanSeed(path) is int seed && !BigMaker.Planned(seed) ? new LandMaking(seed) : null;

        /// <summary>
        /// The land, and then what its first frame would else load all at once: the cabin, its plan, the player's
        /// own body and tools. One a step, so that the picture goes on moving.
        /// </summary>
        private static IEnumerable<float> Steps(int number, WorldData world)
        {
            foreach (float share in AdventureMaker.Make(number, 1, world)) yield return share * Land;
            var models = new List<string> { "CabinShell", "CabinDeck", "CabinRoom", "PlayerArms", "PlayerBody" };
            foreach ((string model, string _, string _, string _) in CabinRooms.Plugs) models.Add(model);
            foreach (string tool in Tools.Order) models.Add(Items.Of(tool).Model);
            Plan.Load(CabinRooms.PlanFile(CabinRooms.Main));
            for (int i = 0; i < models.Count; i++)
            {
                yield return Land + (1f - Land) * i / models.Count;
                if (!string.IsNullOrEmpty(models[i])) Models.Get(models[i]);
            }
        }

        /// <summary>The land is made and loaded, whether or not the line is drawn.</summary>
        public bool Made => share >= 1f;

        /// <summary>Some steps. True when the land is made and the line is drawn.</summary>
        public bool Step(float seconds)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            // A page left alone draws fewer pictures (Calm): each then does more, so that nobody waits longer.
            int rate = Application.targetFrameRate;
            double most = rate > 0 && rate < 60 ? Share * 60 / rate : Share;
            while (share < 1f && clock.Elapsed.TotalMilliseconds < most)
                share = steps.MoveNext() ? Mathf.Min(.999f, Mathf.Max(share, steps.Current)) : 1f;
            inked = Mathf.MoveTowards(inked, share, seconds * Drawn);
            return share >= 1f && inked >= 1f;
        }

        public void Stop()
        {
            steps?.Dispose();
            steps = null;
        }

        /// <summary>The words of what is being made and the line of ink, across this rect.</summary>
        public void Draw(Rect at)
        {
            float u = Paper.Unit;
            Paper.Write(new Rect(at.x, at.center.y - 110f * u, at.width, 60f * u), StartRules.Making(inked), 34f, Paper.Ink);
            const int dabs = 420;
            float from = at.x + 40f * u, long_ = at.width - 80f * u;
            for (int i = 0; i <= dabs * inked; i++)
            {
                float t = i / (float)dabs;
                float y = at.center.y + (Mathf.Sin(t * 17f) * 16f * Mathf.Sin(t * 5f + 1f) + Mathf.Sin(t * 61f) * 2f) * u;
                float thick = (3.5f + Mathf.Sin(t * 43f)) * u;
                Ui.Panel(new Rect(from + t * long_, y, thick, thick), Paper.Ink, thick * .5f);
            }
            Paper.Write(new Rect(at.x, at.center.y + 70f * u, at.width, 34f * u), Code, 24f, Paper.Pencil);
        }
    }
}
