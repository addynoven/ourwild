using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play.PaperPages
{
    /// <summary>What I carry: one cell for every place of the bag, and what the chosen thing is.</summary>
    internal sealed class BagLeaf : PageLeaf
    {
        private readonly Slide slide = new Slide();
        private const float Top = 134f, Side = 628f, Gap = 14f, TextX = 800f, TextWide = Sheet.Right - TextX;
        private const string Hold = "Take in the hand", Rest = "Put out of the hand", EatIt = "Eat", Down = "Put down one", DownAll = "Put down all", ByHand = "Make by hand";

        private readonly List<Pile> piles = new List<Pile>();
        private static readonly string[] deeds = { Hold, Rest, EatIt, Down };
        private string chosen, usesOf, uses;
        private float gridEnds;

        public override string Foot => "Click or Enter chooses";

        public override void Turned()
        {
            usesOf = null;
            Carrying.Places(Bag, piles);
            if (chosen == null || Bag.Count(chosen) == 0) chosen = piles.Count > 0 ? piles[0].Item : null;
        }

        /// <summary>What the right side speaks of: the thing under the pointer, else the chosen one.</summary>
        private string Shown => Sheet.Group == "bag" && !Sheet.ByKeys && Bag.Count(Sheet.What) > 0 ? Sheet.What : chosen;

        public override void Came(string group, string what)
        {
            if (group == "bag") chosen = what;
        }

        public override void Draw()
        {
            Carrying.Places(Bag, piles);
            if (chosen != null && Bag.Count(chosen) == 0) chosen = piles.Count > 0 ? piles[0].Item : null;
            Grid();
            int free = Mathf.Max(0, Bag.Places - Bag.Used);
            Sheet.Text(Sheet.Left, gridEnds + 4f, Side, 28f, free == 0 ? "No free place" : free == 1 ? "1 free place" : free + " free places", 20f,
                free == 0 ? Sheet.Rust : Sheet.Soft);
            string item = Shown;
            if (item == null)
            {
                Sheet.Name(TextX, Top + 60f, "Nothing in here yet", 40f, Sheet.Ink);
                Sheet.Text(TextX, Top + 124f, TextWide, 80f, "The forest is full of things. What I pick up lies here.", 22f, Sheet.Soft);
                Sheet.Button("do", ByHand, TextX, 744f, ByHand, true, true);
                return;
            }
            Told(item);
        }

        private void Grid()
        {
            bool finger = StudioScreen.Touching;
            int places = Mathf.Max(Bag.Places, piles.Count), across = places <= 16 ? 4 : places <= 25 || finger ? 5 : places <= 36 ? 6 : 8;
            int rows = (places + across - 1) / across;
            // Under a finger the places stay large, and a full bag slides.
            float cell = (Side + Gap) / Mathf.Max(across, finger ? 4 : Mathf.Max(rows, 4)) - Gap;
            float window = (finger ? Mathf.Min(rows, across) : rows) * (cell + Gap);
            gridEnds = Top + window;
            slide.Tick(finger ? rows * (cell + Gap) : 0f, window);
            if (finger) Sheet.Clip(Sheet.Left, Top, Side, window);
            string held = Play.Me.Held;
            string before = null;
            for (int i = 0; i < places; i++)
            {
                float x = Sheet.Left + i % across * (cell + Gap), y = Top + i / across * (cell + Gap) - slide.Now;
                if (i >= piles.Count)
                {
                    // A free place: only its corner points, so that the page stays calm.
                    Sheet.Fill(x, y, cell, cell, new Color(Sheet.Ink.r, Sheet.Ink.g, Sheet.Ink.b, .035f), 10f);
                    continue;
                }
                Pile pile = piles[i];
                bool first = pile.Item != before;
                before = pile.Item;
                bool on = pile.Item == chosen;
                Sheet.Fill(x, y, cell, cell, on ? new Color(Sheet.Gold.r, Sheet.Gold.g, Sheet.Gold.b, .62f) : new Color(Sheet.Ink.r, Sheet.Ink.g, Sheet.Ink.b, .06f), 10f);
                float icon = cell * .74f;
                Sheet.Icon(pile.Item, x + (cell - icon) / 2f, y + (cell - icon) / 2f - cell * (first && pile.Item == held ? .1f : .04f), icon);
                if (pile.Count > 1) Sheet.Text(x, y + cell - 32f, cell - 11f, 26f, pile.Count.ToString(), 21f, Sheet.Ink, TextAnchor.MiddleRight);
                if (first && pile.Item == held) Sheet.Text(x + 10f, y + cell - 31f, cell, 24f, "in the hand", 16f, Sheet.Ink, TextAnchor.MiddleLeft);
                // A second stack of the same kind chooses the same thing.
                if (first) Sheet.Press("bag", pile.Item, x, y, cell, cell);
            }
            if (finger) Sheet.Unclip();
        }

        public override void Drag(Vector2 from, float up)
        {
            if (from.x < Sheet.At(Sheet.Left + Side, 0f, 0f, 0f).x) slide.By(up);
        }

        private static string KindOf(ItemKind kind)
        {
            switch (kind)
            {
                case ItemKind.Material: return "To build with";
                case ItemKind.Food: return "From the forest and the garden";
                case ItemKind.Plant: return "Plant";
                case ItemKind.Mushroom: return "Mushroom";
                case ItemKind.Fish: return "Fish";
                case ItemKind.Seed: return "To sow";
                case ItemKind.Meal: return "Meal";
                case ItemKind.Tool: return "Tool";
                default: return "Found";
            }
        }

        private void Told(string item)
        {
            ItemInfo info = Items.Of(item);
            Sheet.Icon(item, TextX - 8f, Top, 168f);
            Sheet.NameFit(TextX + 186f, Top + 32f, info.Name, 50f, TextWide - 186f, Sheet.Ink);
            Sheet.Text(TextX + 188f, Top + 104f, 480f, 30f, KindOf(info.Kind) + (Bag.Count(item) > 1 ? ", " + Bag.Count(item) + " in the bag" : ""), 20f, Sheet.Soft);
            Sheet.Line(TextX, Top + 196f, Sheet.Right, Top + 196f, Sheet.Thin);
            Sheet.Text(TextX, Top + 220f, TextWide, 90f, info.Words, 25f, Sheet.Ink);
            if (usesOf != item)
            {
                usesOf = item;
                uses = Carrying.Kindly(item) ?? string.Join(", ", Carrying.Uses(State, item));
            }
            if (uses.Length > 0)
            {
                Sheet.Text(TextX, Top + 322f, TextWide, 28f, "Good for", 18f, Sheet.Soft);
                Sheet.Text(TextX, Top + 350f, TextWide, 110f, uses, 23f, Sheet.Ink);
            }

            // Further apart under a finger, so that each row is its own.
            float x = TextX, y = StudioScreen.Touching ? 640f : 646f, last = StudioScreen.Touching ? 756f : 744f;
            bool tool = info.Kind == ItemKind.Tool;
            if (tool)
            {
                string words = Play.Me.Held == item ? Rest : Hold;
                Sheet.Button("do", words, x, y, words, true);
            }
            else if (info.Kind == ItemKind.Meal) x += Sheet.Button("do", EatIt, x, y, EatIt, true) + 22f;
            // Tools are not left in the grass; and only what can be picked up again is put down.
            if (!tool && Play.Get<IPlants>() != null)
            {
                x += Sheet.Button("do", Down, x, y, Down, true, true) + 22f;
                if (Bag.Count(item) > 1) Sheet.Button("do", DownAll, x, y, DownAll, true, true);
            }
            Sheet.Button("do", ByHand, TextX, last, ByHand, true, true);
        }

        public override void Press(string group, string what, bool all)
        {
            if (group == "bag")
            {
                chosen = what;
                Page.HearPick();
                // With the keys Enter goes on to what can be done with it.
                if (Sheet.ByKeys)
                    foreach (string deed in deeds)
                        if (Sheet.Has("do", deed))
                        {
                            Sheet.Mark("do", deed, true);
                            break;
                        }
                return;
            }
            string item = chosen;
            switch (what)
            {
                case ByHand: Page.TurnToMake(); return;
                case Hold: Take(item); break;
                case Rest: Take(null); break;
                case EatIt: Eat(item); break;
                case Down: PutDown(item, all ? int.MaxValue : 1); break;
                case DownAll: PutDown(item, int.MaxValue); break;
            }
        }

        private void Take(string tool)
        {
            IHands hands = Play.Get<IHands>();
            if (hands != null) hands.Hold(tool);
            else Play.Me.Held = tool;
            Page.HearPut();
            // One sees it come into the hand.
            Page.Shut();
        }

        private void Eat(string meal)
        {
            if (meal == null || Bag.Count(meal) == 0) return;
            Page.HearPick();
            Page.EatSoon(meal);
            Page.Shut();
        }

        private void PutDown(string item, int count)
        {
            IPlants ground = Play.Get<IPlants>();
            if (item == null || ground == null) return;
            count = Bag.Take(item, count);
            if (count == 0) return;
            float turn = Play.Walker.Yaw * Mathf.Deg2Rad;
            Vector3 at = Play.Walker.Position + new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn)) * .9f;
            ground.Drop(item, count, at);
            Page.HearPut();
            Page.Say(Items.Of(item).Name + ", put down at my feet");
        }
    }
}
