using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play.PaperPages
{
    /// <summary>Crafting and cooking: what can be made here on the left, the chosen one large on the right.</summary>
    internal sealed class MakeLeaf : PageLeaf
    {
        /// <summary>Taller under a finger: 116 units are 44 points on a phone.</summary>
        private static float Row => StudioScreen.Touching ? 116f : 66f;
        private const float Top = 124f, Window = 660f, ListWide = 500f, X = 660f, WideRight = Sheet.Right - X;

        private readonly Slide slide = new Slide();
        private List<Recipe> all = new List<Recipe>();
        private Recipe chosen, refusalOf;

        public override string Foot => Page.Home ? "What lies in the store counts too" : "Only what is in the bag counts here";

        public static string NameOf(Station station)
        {
            switch (station)
            {
                case Station.Campfire: return "Campfire";
                case Station.Stove: return "Stove";
                case Station.Workbench: return "Workbench";
                case Station.Greenhouse: return "Potting table";
                case Station.Desk: return "Desk";
                default: return "By hand";
            }
        }

        /// <summary>The picture of what comes of it; what only teaches shows the tool it is about, or a plan.</summary>
        private static string PictureOf(Recipe recipe)
        {
            if (recipe.Gives != null) return recipe.Gives;
            int cut = recipe.Id.LastIndexOf('_');
            string tool = cut > 0 ? recipe.Id.Substring(0, cut) : recipe.Id;
            return Items.Known(tool) ? tool : "blueprint";
        }

        private static string WordsOf(Recipe recipe)
        {
            if (recipe.Learns != null && Perks.Words.TryGetValue(recipe.Learns, out string perk)) return perk;
            if (recipe.Gives == null) return Blueprints.Of(recipe.Learns)?.Words ?? "Made once, good for ever.";
            string kindly = Carrying.Kindly(recipe.Gives);
            return kindly == null ? Items.Of(recipe.Gives).Words : "Good for " + kindly;
        }

        private static bool Cooks(Recipe recipe) => recipe.At == Station.Campfire || recipe.At == Station.Stove;

        /// <summary>Sorted once when one turns to it: rows do not jump about under the pointer.</summary>
        public override void Turned()
        {
            all = Workshop.List(State, Play.Me, Page.Station, Page.Home);
            Recipe now = Page.Work.Now.Recipe;
            if (now != null && all.Contains(now)) chosen = now;
            else if (chosen == null || !all.Contains(chosen)) chosen = all.Count > 0 ? all[0] : null;
            int at = all.IndexOf(chosen);
            if (at >= 0) slide.Show(at * Row, (at + 1) * Row, Window);
        }

        public override void Came(string group, string what)
        {
            if (group == "recipe") chosen = Book.Recipe(what);
        }

        public override void Wheel(float up) => slide.By(-up * Row);
        public override void Drag(Vector2 from, float up) => slide.By(up);

        public override void Draw()
        {
            if (all.Count == 0)
            {
                Sheet.Name(Sheet.Left, Top + 60f, "Nothing to make here yet", 40f, Sheet.Ink);
                Sheet.Text(Sheet.Left, Top + 124f, 800f, 80f, "New rooms and found plans bring new ideas.", 22f, Sheet.Soft);
                return;
            }
            List();
            Sheet.Line(X - 48f, 124f, X - 48f, 796f, Sheet.Thin);
            if (chosen != null) Large(chosen);
        }

        private void List()
        {
            if (Sheet.ByKeys && Sheet.Group == "recipe")
            {
                int at = all.FindIndex(r => r.Id == Sheet.What);
                if (at >= 0) slide.Show(at * Row, (at + 1) * Row, Window);
            }
            slide.Tick(all.Count * Row, Window);
            float low = (Row - 66f) / 2f;
            Making making = Page.Work.Now;
            Sheet.Clip(Sheet.Left - 14f, Top, ListWide + 28f, Window);
            for (int i = 0; i < all.Count; i++)
            {
                Recipe recipe = all[i];
                float y = Top + i * Row - slide.Now;
                Sheet.Press("recipe", recipe.Id, Sheet.Left - 10f, y + 2f, ListWide + 20f, Row - 4f);
                if (y > Top + Window || y < Top - Row) continue;
                bool can = Workshop.Can(State, Play.Me, recipe, Page.Home), on = recipe == chosen;
                if (on) Sheet.Fill(Sheet.Left - 10f, y + 2f, ListWide + 20f, Row - 4f, new Color(Sheet.Gold.r, Sheet.Gold.g, Sheet.Gold.b, .62f), 8f);
                Sheet.Icon(PictureOf(recipe), Sheet.Left, y + low + 7f, 52f, can || on ? 1f : .55f);
                Sheet.NameFit(Sheet.Left + 70f, y + low + 14f, recipe.Name, 27f, ListWide - 200f, can || on ? Sheet.Ink : Sheet.Soft);
                bool running = making.Recipe == recipe;
                int missing = can || running ? 0 : Workshop.Short(State, Play.Me, recipe, Page.Home);
                Sheet.Text(Sheet.Left + ListWide - 132f, y, 126f, Row, running ? "in the making" : Workshop.Spent(State, recipe) ? "done" : can ? "" : missing == 1 ? "1 missing" : missing + " missing", 17f,
                    can || running ? Sheet.Ink : Sheet.Soft, TextAnchor.MiddleRight);
                if (running) Sheet.Filling(Sheet.Left + 70f, y + Row - 9f, ListWide - 80f, making.Share);
            }
            Sheet.Unclip();
            if (all.Count * Row > Window)
            {
                float share = Window / (all.Count * Row);
                Sheet.Fill(Sheet.Left + ListWide + 18f, Top + slide.Now * share, 4f, Window * share, Sheet.Thin, 2f);
            }
        }

        private void Large(Recipe recipe)
        {
            Sheet.Icon(PictureOf(recipe), X - 8f, Top, 160f);
            Sheet.NameFit(X + 176f, Top + 22f, recipe.Count > 1 ? $"{recipe.Name}, {recipe.Count}" : recipe.Name, 48f, WideRight - 176f, Sheet.Ink);
            Sheet.Text(X + 178f, Top + 94f, WideRight - 178f, 60f, WordsOf(recipe), 21f, Sheet.Soft);

            float high = Mathf.Min(78f, 330f / Mathf.Max(1, recipe.Needs.Length)), y = Top + 196f;
            Sheet.Line(X, y - 12f, Sheet.Right, y - 12f, Sheet.Thin);
            foreach (Need need in recipe.Needs)
            {
                int have = Workshop.Have(State, Play.Me, need.Item, Page.Home);
                Needed(Sheet, X, y, WideRight, high, need.Item, have, need.Count);
                y += high;
            }

            Making making = Page.Work.Now;
            const float buttonY = 690f;
            bool cook = Cooks(recipe);
            if (making.Busy)
            {
                bool this_ = making.Recipe == recipe;
                Sheet.Filling(X, buttonY + 10f, WideRight, making.Share);
                string name = making.Recipe.Name;
                int left = Mathf.CeilToInt(Mathf.Max(0f, making.Left));
                string words = making.Ready ? $"{name}: ready, and waits for a free place in the bag"
                    : making.By == Making.Hand.Asked || left == 0 ? "One moment"
                    : this_ ? $"{left} seconds to go. I may leave, it goes on without me."
                    : $"First {name.ToLowerInvariant()}, {left} seconds to go";
                Sheet.Text(X, buttonY + 26f, WideRight, 34f, words, 21f, Sheet.Ink);
                return;
            }
            bool can = Workshop.Can(State, Play.Me, recipe, Page.Home);
            float wide = Sheet.Button("do", "make", X, buttonY, cook ? "Cook" : "Make", can);
            bool spent = Workshop.Spent(State, recipe);
            string aside = spent ? "This is done for good" : !can ? "Something is still missing" : refusalOf == recipe && Page.Work.Refusal != null ? Page.Work.Refusal : recipe.Seconds >= 1f ? $"Takes {Mathf.RoundToInt(recipe.Seconds * (1f - Play.Kind("hands")))} seconds" : "";
            float age = Time.unscaledTime - Page.Work.FinishedAt;
            if (Page.Work.Finished == recipe.Id && age < 4f) aside = recipe.Gives == null ? "Done, and learned for good" : Bag.Count(recipe.Gives) == 0 ? "Done" : recipe.Count > 1 ? "Done. They are in the bag" : "Done. It is in the bag";
            Sheet.Text(X + wide + 26f, buttonY, WideRight - wide - 26f, 58f, aside, 21f, Sheet.Soft, TextAnchor.MiddleLeft);
        }

        /// <summary>One thing that is needed: its picture, its name and "3 of 5".</summary>
        internal static void Needed(Sheet sheet, float x, float y, float wide, float high, string item, int have, int count)
        {
            float icon = Mathf.Min(58f, high - 8f);
            bool enough = have >= count;
            sheet.Icon(item, x, y + (high - icon) / 2f, icon, enough ? 1f : .75f);
            sheet.Text(x + 78f, y, wide - 320f, high, Items.Of(item).Name, 24f, Sheet.Ink, TextAnchor.MiddleLeft);
            // More than it takes: said quietly beside it.
            if (have > count) sheet.Text(x + wide - 300f, y, 190f, high, $"{have} there", 18f, Sheet.Soft, TextAnchor.MiddleRight);
            sheet.Text(x + wide - 100f, y, 92f, high, $"{Mathf.Min(have, count)} of {count}", 24f, enough ? Sheet.Ink : Sheet.Rust, TextAnchor.MiddleRight);
            sheet.Line(x, y + high, x + wide, y + high, new Color(Sheet.Ink.r, Sheet.Ink.g, Sheet.Ink.b, .14f), 1f);
        }

        public override void Press(string group, string what, bool all_)
        {
            if (group == "recipe")
            {
                chosen = Book.Recipe(what);
                Page.HearPick();
                // With the keys Enter goes on to the button, so that Enter twice makes it.
                if (Sheet.ByKeys && Sheet.Has("do", "make")) Sheet.Mark("do", "make", true);
                return;
            }
            if (chosen == null || !Page.Work.Begin(chosen, Page.Home)) return;
            refusalOf = chosen;
            Page.HearPut();
            // What goes into it leaves its row; the picture of the making is the line.
            if (Sheet.ByKeys) Sheet.Mark("recipe", chosen.Id, true);
        }
    }
}
