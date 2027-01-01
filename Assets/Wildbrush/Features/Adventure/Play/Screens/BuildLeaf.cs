using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play.PaperPages
{
    /// <summary>The cabin drawn from above, the lake at the foot of the page. Choosing a room shows its steps.</summary>
    internal sealed class BuildLeaf : PageLeaf
    {
        // One metre of the house on the page; x and the way to the lake are turned, so that nothing is mirrored.
        private const float Metre = 31f, HouseX = 262f, HouseY = 352f, UpX = 650f, UpY = 352f, X = 860f, WideRight = Sheet.Right - X;

        private static readonly Color Wash = new Color32(206, 178, 138, 120), Water = new Color32(86, 122, 132, 150), Mist = new Color32(150, 146, 140, 255);

        private List<RoomPlan> rooms = new List<RoomPlan>();
        private RoomPlan chosen;

        public override string Foot => "Filled is built, dashed can be built";

        public override void Turned()
        {
            string id = chosen?.Id;
            rooms = House.Of(State);
            chosen = rooms.Find(r => r.Id == id) ?? rooms.Find(r => r.Look == RoomLook.Possible && State.CanPay(Play.Me, r.Next.Needs, true)) ??
                rooms.Find(r => r.Look == RoomLook.Possible) ?? rooms[0];
        }

        public override void Came(string group, string what)
        {
            if (group == "room") chosen = rooms.Find(r => r.Id == what);
        }

        private const float ChipWindow = 250f;
        private readonly Slide chips = new Slide();

        public override void Drag(Vector2 from, float up)
        {
            Rect list = Sheet.At(500f, 566f, 300f, ChipWindow);
            if (list.Contains(from)) chips.By(up);
        }

        private static Box Paper(Box floor, bool up)
        {
            float x = up ? UpX : HouseX, y = up ? UpY : HouseY;
            return new Box(x - (floor.X + floor.W) * Metre, y + floor.Y * Metre, floor.W * Metre, floor.H * Metre);
        }

        public override void Draw()
        {
            Lake();
            // Fog first: it lies behind the walls that are there.
            foreach (RoomPlan room in rooms)
                if (room.Floor.W > 0f && room.Look == RoomLook.Fog) Fog(room);
            // The house that is always there, below and above.
            Main(new Box(-4f, -3f, 8f, 6f), false, "Cabin");
            Deck();
            Main(new Box(-4f, -3f, 8f, 6f), true, "Loft");
            Sheet.Text(UpX - 160f, 452f, 320f, 26f, "Upstairs", 18f, Sheet.Soft, TextAnchor.MiddleCenter);

            float chip = 0f;
            bool finger = StudioScreen.Touching;
            float pitch = finger ? TouchSums.Row : 40f, tall = finger ? TouchSums.Row - 12f : 36f;
            int listed = 0;
            foreach (RoomPlan room in rooms)
                if (room.Floor.W <= 0f && room.Look != RoomLook.Fog) listed++;
            chips.Tick(finger ? listed * pitch : 0f, ChipWindow);
            foreach (RoomPlan room in rooms)
                if (room.Floor.W > 0f) Room(room);
                else
                {
                    // What is no room of the house stands in a small list beside the pier.
                    if (room.Look == RoomLook.Fog || !finger && chip > 5f) continue;
                    float y = 566f + chip++ * pitch - chips.Now;
                    if (finger) Sheet.Clip(500f, 566f, 300f, ChipWindow);
                    bool on = room == chosen;
                    if (on) Sheet.Fill(500f, y, 300f, tall, new Color(Sheet.Gold.r, Sheet.Gold.g, Sheet.Gold.b, .62f), 6f);
                    Sheet.NameFit(512f, y + (tall - 36f) / 2f + 4f, room.Name, 21f, 276f, room.Look == RoomLook.Built ? Sheet.Ink : Sheet.Soft);
                    Sheet.Press("room", room.Id, 500f, y, 300f, tall);
                    if (finger) Sheet.Unclip();
                }

            Sheet.Line(X - 40f, 124f, X - 40f, 796f, Sheet.Thin);
            Told(chosen);
        }

        private void Lake()
        {
            // Short strokes of water where the lake is, denser to the foot of the page.
            for (int row = 0; row < 7; row++)
                for (int i = 0; i < 9; i++)
                {
                    float x = Sheet.Left + 8f + (i * 53f + row * 31f) % 430f, y = HouseY + 9.2f * Metre + row * 21f;
                    float wide = 16f + (i * 7 + row * 5) % 19;
                    if (y < 800f) Sheet.Line(x, y, x + wide, y, Water, 1.6f);
                }
        }

        private void Main(Box floor, bool up, string words)
        {
            Box at = Paper(floor, up);
            Sheet.Fill(at.X, at.Y, at.W, at.H, Sheet.Paper);
            Sheet.Fill(at.X, at.Y, at.W, at.H, Wash);
            Sheet.Ruled(at, Sheet.Ink, 2.6f);
            Sheet.Name(at.X, at.MidY - 14f, words, 21f, Sheet.Ink, TextAnchor.MiddleCenter, at.W);
        }

        private void Deck()
        {
            Box at = Paper(new Box(-4.2f, 3.03f, 9.6f, 3.77f), false);
            Sheet.Fill(at.X, at.Y, at.W, at.H, Sheet.Paper);
            for (float y = at.Y + 12f; y < at.Y + at.H; y += 12f) Sheet.Line(at.X, y, at.X + at.W, y, new Color(Sheet.Ink.r, Sheet.Ink.g, Sheet.Ink.b, .13f), 1f);
            Sheet.Ruled(at, Sheet.Soft, 1.6f, 3f);
        }

        private void Fog(RoomPlan room)
        {
            const float over = 26f;
            Box at = Paper(room.Floor, room.Upstairs);
            Ui.Draw(Sheet.At(at.X - over, at.Y - over, at.W + over * 2f, at.H + over * 2f), "pool", new Color(Mist.r, Mist.g, Mist.b, room == chosen ? .6f : .36f));
        }

        private void Room(RoomPlan room)
        {
            Box at = Paper(room.Floor, room.Upstairs);
            bool on = room == chosen;
            Rect place = Sheet.At(at.X, at.Y, at.W, at.H);
            if (room.Look == RoomLook.Fog)
            {
                Sheet.Name(at.X, at.MidY - 24f, "?", 36f, on ? Sheet.Ink : Sheet.Soft, TextAnchor.MiddleCenter, at.W);
            }
            else
            {
                Sheet.Fill(at.X, at.Y, at.W, at.H, Sheet.Paper);
                if (room.Look == RoomLook.Built) Sheet.Fill(at.X, at.Y, at.W, at.H, Wash);
                if (on) Ui.Fill(place, new Color(Sheet.Gold.r, Sheet.Gold.g, Sheet.Gold.b, .55f));
                Sheet.Ruled(at, room.Look == RoomLook.Built ? Sheet.Ink : Sheet.Soft, room.Look == RoomLook.Built ? 2.4f : 1.8f, room.Look == RoomLook.Built ? 5f : 0f, room.Look == RoomLook.Possible);
                Sheet.NameFit(at.X + 6f, at.MidY - 20f, room.Name, 20f, at.W - 12f, Sheet.Ink, TextAnchor.MiddleCenter);
                // Its steps as dots, the built ones filled.
                float x = at.MidX - (room.Cards.Count - 1) * 9f;
                foreach (UpgradeCard card in room.Cards)
                {
                    bool built = State.Built.Contains(card.Id);
                    Sheet.Fill(x - 5f, at.MidY + 14f, 10f, 10f, Sheet.Ink, 5f);
                    if (!built) Sheet.Fill(x - 3.5f, at.MidY + 15.5f, 7f, 7f, Sheet.Paper, 3.5f);
                    x += 18f;
                }
            }
            Sheet.Press("room", room.Id, at.X, at.Y, at.W, at.H);
        }

        private void Told(RoomPlan room)
        {
            if (room == null) return;
            UpgradeCard next = room.Next;
            bool secret = room.Look == RoomLook.Fog;
            Sheet.NameFit(X, 122f, secret ? "Not yet known" : room.Name, 46f, WideRight, Sheet.Ink);
            if (secret)
            {
                Sheet.Text(X, 194f, WideRight, 80f, next == null ? "There is room for something here. It will show itself." : House.Before(State, next) ?? "", 23f, Sheet.Soft);
                return;
            }

            float y = 194f;
            foreach (UpgradeCard card in room.Cards)
            {
                bool built = State.Built.Contains(card.Id), now = card == next;
                Color ink = built || now ? Sheet.Ink : Sheet.Soft;
                Sheet.Name(X, y, card.Step.ToString(), 24f, ink, TextAnchor.UpperLeft, 40f);
                Sheet.NameFit(X + 36f, y, string.IsNullOrEmpty(card.Name) ? room.Name : card.Name, 24f, WideRight - 170f, ink);
                Sheet.Text(X + WideRight - 130f, y, 130f, 32f, built ? "built" : now ? "next" : "later", 18f, ink, TextAnchor.MiddleRight);
                y += 38f;
            }
            y += 6f;
            Sheet.Line(X, y, Sheet.Right, y, Sheet.Thin);
            y += 14f;
            if (next == null)
            {
                Sheet.Text(X, y, WideRight, 60f, "All done. It could not be finer.", 23f, Sheet.Soft);
                return;
            }
            if (!string.IsNullOrEmpty(next.Words))
            {
                Sheet.Text(X, y, WideRight, 60f, next.Words, 21f, Sheet.Ink);
                y += 38f;
            }
            foreach (string line in Opens(next))
            {
                // Two lines when many things open at once.
                float tall = line.Length > 58 ? 50f : 27f;
                Sheet.Text(X, y, WideRight, tall, line, 19f, Sheet.Soft);
                y += tall;
            }
            y += 6f;

            const float buttonY = 734f;
            string before = House.Before(State, next);
            if (before != null)
            {
                Sheet.Text(X, buttonY, WideRight, 58f, before, 23f, Sheet.Ink, TextAnchor.MiddleLeft);
                return;
            }
            float high = Mathf.Min(64f, (buttonY - 14f - y) / Mathf.Max(1, next.Needs.Length));
            foreach (Need need in next.Needs)
            {
                MakeLeaf.Needed(Sheet, X, y, WideRight, high, need.Item, State.Have(Play.Me, need.Item), State.Cost(need));
                y += high;
            }
            bool can = State.CanPay(Play.Me, next.Needs, true);
            float wide = Sheet.Button("do", "build", X, buttonY, room.Step > 0 ? "Make it finer" : "Build it", can);
            if (!can) Sheet.Text(X + wide + 24f, buttonY, WideRight - wide - 24f, 58f, "Something is still missing", 21f, Sheet.Soft, TextAnchor.MiddleLeft);
        }

        private UpgradeCard opensOf;
        private List<string> opens;

        private List<string> Opens(UpgradeCard card)
        {
            if (opensOf == card) return opens;
            opensOf = card;
            return opens = House.Opens(card);
        }

        public override void Press(string group, string what, bool all)
        {
            if (group == "room")
            {
                chosen = rooms.Find(r => r.Id == what);
                Page.HearPick();
                if (Sheet.ByKeys && Sheet.Has("do", "build")) Sheet.Mark("do", "build", true);
                return;
            }
            UpgradeCard card = chosen?.Next;
            if (card == null || !State.Open(card) || !State.CanPay(Play.Me, card.Needs, true) || !State.Build(Play.Me, card)) return;
            Page.HearPut();
            // The page goes away and the cabin does the rest before one's eyes.
            Play.Tell("built", card.Id);
            Page.Shut();
        }
    }
}
