using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play.PaperPages
{
    /// <summary>Bag left, store right. A click moves one, with Shift the whole pile.</summary>
    internal sealed class StoreLeaf : PageLeaf
    {
        private const float Top = 170f, Cell = 104f, Gap = 12f, Pitch = Cell + Gap, Window = 5f * Pitch;
        private const int BagAcross = 5, StoreAcross = 7;
        private const float StoreX = Sheet.Right - StoreAcross * Pitch + Gap, BagX = Sheet.Left;
        private const string Away = "Put away what today does not need";

        private readonly List<Pile> mine = new List<Pile>(), stored = new List<Pile>();
        private readonly Slide bagSlide = new Slide(), storeSlide = new Slide();

        public override string Foot => "Click or Enter moves one, with Shift all of it";

        public override void Draw()
        {
            Carrying.Kinds(Bag, mine);
            Carrying.Kinds(State.Store, stored);
            Head(BagX, BagAcross, "My bag", Bag);
            Head(StoreX, StoreAcross, "Store", State.Store);
            Sheet.Line((BagX + BagAcross * Pitch + StoreX - Gap) / 2f, 120f, (BagX + BagAcross * Pitch + StoreX - Gap) / 2f, Top + Window, Sheet.Thin);
            Grid("bag", mine, BagX, BagAcross, bagSlide, "Empty. Everything has its place.");
            Grid("store", stored, StoreX, StoreAcross, storeSlide, "Nothing in store yet.");

            string item = Sheet.Group == "bag" || Sheet.Group == "store" ? Sheet.What : null;
            if (item != null && Bag.Count(item) + State.Store.Count(item) > 0)
            {
                ItemInfo info = Items.Of(item);
                float wide = Sheet.NameWide(info.Name, 26f);
                Sheet.Name(StoreX, 768f, info.Name, 26f, Sheet.Ink);
                Sheet.Text(StoreX + wide + 18f, 766f, Sheet.Right - StoreX - wide - 18f, 40f, info.Words, 19f, Sheet.Soft, TextAnchor.MiddleLeft);
            }
            bool any = false;
            foreach (Pile pile in mine) any |= !Carrying.ForToday(State, pile.Item);
            Sheet.Button("do", Away, BagX, 756f, Away, any);
        }

        private void Head(float x, int across, string words, Bag bag)
        {
            Sheet.Name(x, 116f, words, 30f, Sheet.Ink);
            int free = Mathf.Max(0, bag.Places - bag.Used);
            Sheet.Text(x, 122f, across * Pitch - Gap, 30f, free == 0 ? "full" : free + " free of " + bag.Places, 19f, free == 0 ? Sheet.Rust : Sheet.Soft, TextAnchor.MiddleRight);
        }

        private void Grid(string group, List<Pile> piles, float x0, int across, Slide slide, string empty)
        {
            if (piles.Count == 0)
            {
                Sheet.Text(x0, Top + 20f, across * Pitch - Gap, 60f, empty, 21f, Sheet.Soft);
                return;
            }
            int rows = (piles.Count + across - 1) / across;
            // Keys walk the list and take the window with them.
            if (Sheet.ByKeys && Sheet.Group == group)
            {
                int at = piles.FindIndex(p => p.Item == Sheet.What);
                if (at >= 0) slide.Show(at / across * Pitch, at / across * Pitch + Cell, Window - Gap);
            }
            slide.Tick(rows * Pitch - Gap, Window - Gap);
            Sheet.Clip(x0 - 2f, Top - 2f, across * Pitch, Window);
            for (int i = 0; i < piles.Count; i++)
            {
                float x = x0 + i % across * Pitch, y = Top + i / across * Pitch - slide.Now;
                Pile pile = piles[i];
                Sheet.Press(group, pile.Item, x, y, Cell, Cell);
                if (y > Top + Window || y < Top - Cell) continue;
                Sheet.Fill(x, y, Cell, Cell, new Color(Sheet.Ink.r, Sheet.Ink.g, Sheet.Ink.b, .06f), 9f);
                Sheet.Icon(pile.Item, x + 14f, y + 8f, 76f);
                if (pile.Count > 1) Sheet.Text(x, y + Cell - 30f, Cell - 9f, 26f, pile.Count.ToString(), 20f, Sheet.Ink, TextAnchor.MiddleRight);
                if (group == "bag" && pile.Item == Play.Me.Held) Sheet.Text(x + 8f, y + Cell - 28f, Cell, 22f, "in hand", 16f, Sheet.Ink, TextAnchor.MiddleLeft);
            }
            Sheet.Unclip();
            if (rows * Pitch > Window + 1f)
            {
                // How much more there is, as a short stroke at the side.
                float length = Window - Gap, share = length / (rows * Pitch - Gap);
                float far = x0 + across * Pitch - Gap + 8f;
                Sheet.Fill(far, Top + slide.Now * share, 4f, length * share, Sheet.Thin, 2f);
            }
        }

        public override void Drag(Vector2 from, float up) =>
            (from.x < Sheet.At((BagX + BagAcross * Pitch + StoreX - Gap) / 2f, 0f, 0f, 0f).x ? bagSlide : storeSlide).By(up);

        public override void Wheel(float up)
        {
            // Over the bag it slides the bag, anywhere else the store.
            (Sheet.Group == "bag" ? bagSlide : storeSlide).By(-up * Pitch);
        }

        public override void Press(string group, string what, bool all)
        {
            if (group == "do")
            {
                List<Pile> went = Carrying.PutAway(State, Play.Me);
                foreach (Pile pile in went) Fly(pile.Item, "bag", "store");
                if (went.Count > 0) Page.HearPut();
                bool left = false;
                foreach (string item in Bag.Order) left |= !Carrying.ForToday(State, item);
                Page.Say(left ? "The store is full" : "All put away");
                return;
            }
            bool store = group == "bag";
            Bag from = store ? Bag : State.Store, to = store ? State.Store : Bag;
            Rect place = Sheet.Where(group, what, default);
            int moved = Carrying.Move(from, to, what, all ? int.MaxValue : 1);
            if (moved == 0)
            {
                Page.Say(store ? "The store is full" : "The bag is full");
                return;
            }
            Page.Fly(what, place, store ? "store" : "bag", Middle(store));
            Page.HearPut();
            // A tool that is put away leaves the hand.
            if (store && what == Play.Me.Held && Bag.Count(what) == 0)
            {
                IHands hands = Play.Get<IHands>();
                if (hands != null) hands.Hold(null);
                else Play.Me.Held = null;
            }
        }

        private void Fly(string item, string from, string to) => Page.Fly(item, Sheet.Where(from, item, Middle(false)), to, Middle(true));

        private Rect Middle(bool store) => store
            ? Sheet.At(StoreX + StoreAcross * Pitch / 2f, Top + Window / 2f, Cell, Cell)
            : Sheet.At(BagX + BagAcross * Pitch / 2f, Top + Window / 2f, Cell, Cell);
    }
}
