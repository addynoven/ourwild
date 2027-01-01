using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play.Wild
{
    /// <summary>The animals: their minds (<see cref="Wilds"/>), their bodies, their voices, and what one can do with them.</summary>
    internal sealed partial class AnimalsPart : Part, IAnimals
    {
        private static readonly Wildlife.Kind[] replaced =
        {
            Wildlife.Kind.Deer, Wildlife.Kind.Rabbit, Wildlife.Kind.Fox, Wildlife.Kind.Songbird, Wildlife.Kind.Duck, Wildlife.Kind.Owl, Wildlife.Kind.Squirrel
        };
        private static readonly string[] fish = { "fish_minnow", "fish_perch", "fish_trout", "fish_pike", "fish_char", "fish_eel" };
        private static readonly string[] berries = { "berry_red", "berry_blue" };
        private static readonly string[] eatable = fish.Concat(berries).ToArray();
        private const float FallAsleep = 1.4f, Darkens = 1.5f;

        private Wilds wilds;
        private Friendship friends;
        private AnimalVoices voices;
        private readonly Dictionary<Beast, BeastView> shown = new Dictionary<Beast, BeastView>();
        private readonly Dictionary<string, Stack<BeastView>> spare = new Dictionary<string, Stack<BeastView>>();
        private readonly List<Beast> gone = new List<Beast>();
        private readonly Dictionary<Food, (Transform at, float since)> plates = new Dictionary<Food, (Transform, float)>();
        private readonly List<Food> eaten = new List<Food>();

        private Vector3 was;
        private float speed, ripple, asksFood, hinted = -99f, dark, sleptAt = -1f;
        private int nextFood, metDay, met;
        private readonly float[] looked = new float[Enum.GetValues(typeof(Species)).Length];
        private bool carried, fetched;
        private readonly Queue<(string words, float seconds)> words = new Queue<(string, float)>();
        private float wordsIn;
        private string feed, feedWords;
        private readonly Action leave, stroke;

        private AnimalsPart()
        {
            leave = Leave;
            stroke = Stroke;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join() => Parts.Add("animals", 40, () => new AnimalsPart());

        public float Fox => (float)(friends?.Trust ?? 0);

        public override void Begin()
        {
            foreach (Wildlife.Kind kind in replaced) Play.Studio.Herd.Without.Add(kind);
            friends = new Friendship(Play.State.Numbers);
            friends.Day(Play.State.Day);
            wilds = new Wilds(Play.World, friends, Play.World.Seed ^ Play.State.Day * 7919);
            // No model, no animal: a bear nobody sees must not send anyone to bed.
            foreach (Species species in Enum.GetValues(typeof(Species)))
                if (Models.Get(Nature.Of(species).Model) == null)
                    wilds.Without.Add(species);
            wilds.SeenBear = Play.State.Find("bear") != null;
            voices = new AnimalVoices(Play.Random);
            MakeTraces();
            was = Play.Walker.Position;
        }

        public override void End()
        {
            foreach (Wildlife.Kind kind in replaced) Play.Studio.Herd.Without.Remove(kind);
            foreach (BeastView view in shown.Values) view.Dispose();
            foreach (Stack<BeastView> pile in spare.Values)
                foreach (BeastView view in pile) view.Dispose();
            shown.Clear();
            spare.Clear();
            voices?.Dispose();
            FreeTraces();
            if (fetched && Play.Walker != null) Play.Walker.Rooted = false;
        }

        // ---- between parts ----

        public bool BearNear(out Vector3 at)
        {
            at = default;
            float best = 60f;
            foreach (Beast b in wilds.Beasts)
                if (b.Species == Species.Bear && b.Mood != Mood.Sleep && b.Far < best)
                {
                    best = b.Far;
                    at = b.At;
                }
            return best < 60f;
        }

        public void Noise(Vector3 at, float loudness) => wilds.Noise(at, loudness);

        public override void Heard(in Happening what)
        {
            if (what.What == "noise")
            {
                if (Follows) room.SendPart(0, SharedAnimals.Wish(AnimalWish.Noise, at: what.At, amount: what.Amount));
                else wilds.Noise(what.At, what.Amount);
            }
            // With friends the fox's gift and the new day are the host's.
            else if (what.What == "morning" && !Follows)
            {
                friends.Day(Play.State.Day);
                string gift = friends.Gift(Play.State.Day);
                if (gift == null) return;
                if (Play.Get<IPlants>() is IPlants plants && Play.Get<ICabin>() is ICabin cabin)
                {
                    plants.Drop(gift, 1, cabin.Out(new Vector3(4.7f, .56f, 3.4f)));
                    Tell("Something small lies on the deck. There are paw prints", 4f, 3f);
                }
                else
                {
                    Play.Gain(gift);
                    Tell("The fox was here in the night", 4f, 3f);
                }
            }
        }

        /// <summary>One line after the other, never two at once.</summary>
        private void Tell(string line, float seconds = 3f, float wait = 0f)
        {
            if (words.Count > 2) return;
            words.Enqueue((line, seconds));
            wordsIn = Mathf.Max(wordsIn, wait);
        }

        // ---- each frame ----

        public override void Tick(float step)
        {
            Parted();
            untouched = 0f;
            if (Slumber(step)) return;
            wilds.Hour = Play.Hour;
            wilds.Calm = Play.Kind("quiet") * 3f;
            Food_();
            if (Follows)
            {
                wilds.Walker = Me(step);
                shared.Glide(wilds, wilds.Walker.At, step);
            }
            else wilds.Tick(step, Me(step));
            Keep_();
            News();
            Show(step);
            Meet(step);
            Signs(step);
            Ripples(step);
            Feed();
            wordsIn -= step;
            if (words.Count > 0 && wordsIn <= 0f)
            {
                (string line, float seconds) = words.Dequeue();
                Play.Say(line, seconds);
                wordsIn = seconds + .5f;
            }
        }

        /// <summary>Crouching: whoever keeps the head low, or holds C while not running.</summary>
        private bool Low()
        {
            bool low = !Play.Walker.Seated && Play.Walker.Eye.y - Play.Walker.Position.y < 1.38f;
            return low || Play.Keys != null && speed < 3.6f && (Play.Keys.cKey.isPressed || Application.platform != RuntimePlatform.WebGLPlayer && Play.Keys.leftCtrlKey.isPressed);
        }

        private Walker Me(float step)
        {
            Vector3 at = Play.Walker.Position;
            float now = step > 0f ? new Vector2(at.x - was.x, at.z - was.z).magnitude / step : 0f;
            was = at;
            speed = Mathf.Lerp(speed, Mathf.Min(now, 9f), 1f - Mathf.Exp(-7f * step));
            return new Walker
            {
                Slot = Slot, At = at, Yaw = Play.Walker.Yaw, Speed = speed, Low = Low(),
                Away = Play.Walker.Indoors || (Play.Get<ICabin>()?.Inside ?? false) || (Play.Get<ICaves>()?.Inside ?? false)
            };
        }

        private void News()
        {
            bool inside = wilds.Walker.Away;
            foreach ((string what, Beast who, Vector3 at) in wilds.News)
            {
                voices.Hear(what, who, at, Play.Walker.Eye, Play.Walker.Yaw, inside);
                bool fox = who.Species == Species.Fox;
                // With friends: what concerns one walker is said and done only there.
                if (room != null && who.With != Slot && (what == "growl" || what == "came" || what == "reached" || what == "yip" || what == "eyes" || what == "sat")) continue;
                if (Follows && what == "arrived") continue;
                switch (what)
                {
                    case "landed" when who.Species == Species.Duck: Play.Land.Ripple(at.x, at.z, 1f); break;
                    case "eyes": Tell("Two eyes between the trees. They look at you, and are gone", 4f); break;
                    case "ate":
                        Play.Tell("fed", who.Nature.Id, 1f, at);
                        Tell(fox ? FoxWords() : "The bear is content and goes its way");
                        break;
                    case "sat" when fox: Tell(friends.Close ? "Its fur is warm" : "You sit still together for a while"); break;
                    case "rumble": Tell($"Something big growls, far off to the {Way(at)}", 4f); break;
                    case "growl": Hint("Step back, slowly"); break;
                    case "came": Hint(FoodFor(true) != null ? "Leave it something to eat, or step back slowly" : "Stop. Then step back, slowly"); break;
                    case "yip" when wilds.Leads.HasValue && who.For < 1f: Hint("The fox wants to show you something"); break;
                    case "arrived":
                        Play.Tell("found", wilds.Arrived.Type.ToString(), 1f, new Vector3(wilds.Arrived.X, Play.World.Height(wilds.Arrived.X, wilds.Arrived.Z), wilds.Arrived.Z));
                        Tell("This is what the fox wanted to show you");
                        break;
                    case "reached":
                        fetched = true;
                        Play.Walker.Rooted = true;
                        break;
                }
            }
            wilds.News.Clear();
        }

        private string FoxWords() => friends.Close ? "The fox is your friend now"
            : friends.AtHome ? "The fox likes it here. It may stay the night"
            : friends.WillFollow ? "The fox comes along for a while"
            : friends.Trust > .3 ? "The fox looks at you a little longer" : "The fox took it. It will remember";

        private void Hint(string line)
        {
            if (Time.time - hinted < 9f) return;
            hinted = Time.time;
            Play.Say(line, 3f);
        }

        // ---- bodies ----

        private void Show(float step)
        {
            foreach (Beast b in wilds.Beasts)
            {
                if (!shown.TryGetValue(b, out BeastView view))
                {
                    string name = b.Stag && Models.Get("Stag") != null ? "Stag" : b.Nature.Model;
                    view = spare.TryGetValue(name, out Stack<BeastView> pile) && pile.Count > 0 ? pile.Pop() : new BeastView(Models.Get(name), Play.Root, Play.Kit);
                    view.Begin(b);
                    shown[b] = view;
                }
                float width = b.Species == Species.Bear ? .75f : b.Species == Species.Duck ? .2f : .4f;
                GrassTrail.Follow(b.GetHashCode() | 1 << 30, b.At, width, .8f);
                view.Tick(b, step, Mathf.Max(Atmosphere.Night, Mathf.InverseLerp(17f, 19.5f, Play.Hour)));
            }
            if (shown.Count == wilds.Beasts.Count) return;
            gone.Clear();
            foreach (Beast b in shown.Keys)
                if (!wilds.Beasts.Contains(b))
                    gone.Add(b);
            foreach (Beast b in gone)
            {
                BeastView view = shown[b];
                shown.Remove(b);
                view.Hide();
                if (!spare.TryGetValue(view.Name, out Stack<BeastView> pile)) spare[view.Name] = pile = new Stack<BeastView>();
                pile.Push(view);
            }
        }

        /// <summary>One has met an animal when one looks at it for a moment, near enough to know it.</summary>
        private void Meet(float step)
        {
            if (metDay != Play.State.Day)
            {
                metDay = Play.State.Day;
                met = 0;
            }
            foreach (Beast b in wilds.Beasts)
            {
                int kind = (int)b.Species;
                if ((met & 1 << kind) != 0 || b.Mood == Mood.Eyes || b.Far > b.Nature.Meet || !wilds.Watched(b, 20f)) continue;
                if ((looked[kind] += step) < 1f) continue;
                looked[kind] = 0f;
                met |= 1 << kind;
                Play.Tell("met", b.Nature.Id, 1f, b.At);
                if (b.Species == Species.Bear) ItsDen(b.At);
            }
        }

        // ---- signs of the bear ----

        private float signsIn = 5f;
        private int signDay, signed;

        /// <summary>Which way from here, in words: north is +z.</summary>
        private string Way(Vector3 to)
        {
            Vector3 way = to - Play.Walker.Position;
            string[] names = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };
            return names[Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, 360f) / 45f) % 8];
        }

        private Vector3 OnGround(Vector2 at) => new Vector3(at.x, Play.World.Height(at.x, at.y), at.y);

        /// <summary>A bear seen for the first time: where it lives goes into the book and onto the map.</summary>
        private void ItsDen(Vector3 bear)
        {
            if (Play.State.Find(nameof(PlaceType.BearDen)) != null) return;
            Den near = null;
            foreach (Den den in wilds.AllDens)
                if (near == null || (OnGround(den.Home) - bear).sqrMagnitude < (OnGround(near.Home) - bear).sqrMagnitude)
                    near = den;
            if (near == null) return;
            Vector3 home = OnGround(near.Home);
            Play.Tell("found", nameof(PlaceType.BearDen), 1f, home);
            Tell($"A bear. Its den lies to the {Way(home)}: it is in the sketchbook now", 5f);
        }

        /// <summary>
        /// Scratched bark near a den, paw prints where it goes its round: once a day each. Read from the map
        /// alone, so friends find the same.
        /// </summary>
        private void Signs(float step)
        {
            if ((signsIn -= step) > 0f) return;
            signsIn = 1f;
            ShowTraces();
            if (wilds.Walker.Away || wilds.Without.Contains(Species.Bear) || BearNear(out _)) return;
            if (signDay != Play.State.Day)
            {
                signDay = Play.State.Day;
                signed = 0;
            }
            var me = new Vector2(Play.Walker.Position.x, Play.Walker.Position.z);
            for (int i = 0; i < wilds.AllDens.Count; i++)
            {
                Den den = wilds.AllDens[i];
                if ((den.Home - me).magnitude < 45f)
                {
                    if ((signed & 1 << i * 2) != 0) continue;
                    signed |= 1 << i * 2;
                    Tell("Bark scratched off, higher than your head. A bear lives near", 4.5f);
                    return;
                }
                if ((signed & 2 << i * 2) != 0) continue;
                // Its round: everywhere but the den itself.
                for (int k = 1; k < den.Round.Count; k++)
                {
                    if ((den.Round[k] - me).magnitude >= 30f) continue;
                    signed |= 2 << i * 2;
                    Tell($"Big paw prints in the mud. They lead off to the {Way(OnGround(den.Home))}", 4.5f);
                    return;
                }
            }
        }

        private void Ripples(float step)
        {
            if ((ripple -= step) > 0f) return;
            ripple = 1.1f;
            foreach (Beast b in wilds.Beasts)
                if (b.Species == Species.Duck && b.Mood != Mood.Fly && b.Far < 60f)
                    Play.Land.Ripple(b.At.x, b.At.z, b.Speed > .1f ? .5f : .25f);
        }

        // ---- food ----

        /// <summary>What lies there for them: put down here, or a fish or berries that somebody dropped.</summary>
        private void Food_()
        {
            asksFood -= Time.deltaTime;
            if (asksFood <= 0f && !Follows)
            {
                asksFood = .25f;
                nextFood = (nextFood + 1) % eatable.Length;
                IPlants plants = Play.Get<IPlants>();
                if (plants != null)
                    foreach (Beast b in wilds.Beasts)
                    {
                        if (b.Species != Species.Fox && b.Species != Species.Bear) continue;
                        if (!plants.Nearest(eatable[nextFood], b.At, 40f, out Vector3 at, true)) continue;
                        // Berries on the deck are for whoever lives here: a gift of the fox, or of a morning.
                        if (Array.IndexOf(berries, eatable[nextFood]) >= 0 && wilds.Footing.Deck(at.x, at.z)) continue;
                        // Down in a cave it is out of their reach.
                        if (at.y < Play.World.Height(at.x, at.z) - 1f) continue;
                        bool known = false;
                        foreach (Food food in wilds.Foods) known |= (food.At - at).sqrMagnitude < .09f;
                        if (!known) wilds.Foods.Add(new Food { Item = eatable[nextFood], At = at, Given = false });
                    }
                // One that was picked up again is gone.
                foreach (Food food in wilds.Foods)
                    if (!food.Given && food.Left > 0f && (plants == null || !plants.Nearest(food.Item, food.At, .4f, out _, true)))
                        food.Left = 0f;
            }
            // What lay there for anyone is off the ground once it is eaten; of a heap the rest lies on.
            for (int i = wilds.Foods.Count - 1; i >= 0; i--)
            {
                Food food = wilds.Foods[i];
                if (food.Given || !food.Eaten) continue;
                Play.Get<IPlants>()?.Take(food.Item, food.At);
                wilds.Foods.RemoveAt(i);
            }
            // Food a friend left, or the host's as a guest sees it, gets its plate here.
            foreach (Food food in wilds.Foods)
                if (food.Given && food.Left > 0f && !plates.ContainsKey(food))
                    Plate(food);
            foreach (KeyValuePair<Food, (Transform at, float since)> plate in plates)
            {
                Food food = plate.Key;
                float fall = Mathf.Clamp01((Time.time - plate.Value.since) / .3f);
                plate.Value.at.position = food.At + Vector3.up * (.45f * (1f - fall * fall));
                plate.Value.at.localScale = Vector3.one * Mathf.SmoothStep(0f, 1f, food.Left * 1.6f);
                if (food.Left <= 0f || (food.At - Play.Walker.Position).sqrMagnitude > 200f * 200f) eaten.Add(food);
            }
            foreach (Food food in eaten)
            {
                UnityEngine.Object.Destroy(plates[food].at.gameObject);
                plates.Remove(food);
                wilds.Foods.Remove(food);
            }
            eaten.Clear();
        }

        /// <summary>Something in the bag that they like: a bear fish first, the fox berries first.</summary>
        private string FoodFor(bool bear)
        {
            string Of(string[] items)
            {
                foreach (string item in items)
                    if (Play.Me.Bag.Count(item) > 0)
                        return item;
                return null;
            }
            return bear ? Of(fish) ?? Of(berries) : Of(berries) ?? Of(fish);
        }

        private float feedIn;

        /// <summary>Is there someone to leave food for? Asked five times a second.</summary>
        private void Feed()
        {
            if ((feedIn -= Time.deltaTime) > 0f) return;
            feedIn = .2f;
            feed = null;
            if (wilds.Walker.Away || Play.Walker.Seated || Play.Walker.Rowing > 0) return;
            // A seat or a boat at one's hand comes first; the host asks us before them.
            if (Play.Walker.BuildingHint != null || Play.Walker.BoatNear() > 0) return;
            foreach (Beast b in wilds.Beasts)
            {
                bool bear = b.Species == Species.Bear;
                if (!bear && b.Species != Species.Fox || b.Far > (bear ? 36f : 40f)) continue;
                if (b.Mood == Mood.Eyes || b.Mood == Mood.Sleep || b.Mood == Mood.Eat || b.Mood == Mood.Flee || b.Mood == Mood.Curl) continue;
                if (!bear && !wilds.Watched(b, 50f)) continue;
                bool lies = false;
                // Only what was left for it: berries on the deck, out of its reach, must not stand in the way.
                foreach (Food food in wilds.Foods) lies |= food.Given && food.Left > 0f && (food.At - b.At).sqrMagnitude < 40f * 40f;
                if (lies) continue;
                feed = FoodFor(bear);
                if (feed == null) continue;
                feedWords = $"leave {(Array.IndexOf(berries, feed) >= 0 ? "berries" : "a fish")} for the {b.Nature.Id}";
                if (bear) return;
            }
        }

        private Vector3 Before()
        {
            float yaw = Play.Walker.Yaw * Mathf.Deg2Rad;
            Vector3 at = Play.Walker.Position + new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)) * 1.3f;
            at.y = Mathf.Max(Play.World.Height(at.x, at.z), WorldData.WaterLevel);
            return at;
        }

        private void Leave()
        {
            string item = feed;
            if (item == null) return;
            Vector3 at = Before();
            void Put()
            {
                if (Play.Me.Bag.Take(item) == 0) return;
                if (Follows)
                {
                    room.SendPart(0, SharedAnimals.Wish(AnimalWish.Food, item, at));
                    return;
                }
                var food = new Food { Item = item, At = at };
                Plate(food);
                wilds.Foods.Add(food);
            }
            IHands hands = Play.Get<IHands>();
            if (hands == null || !hands.Do("pickup", at, Put)) Put();
        }

        private void Plate(Food food)
        {
            Transform plate = new GameObject("Food").transform;
            plate.SetParent(Play.Root, false);
            plate.position = food.At + Vector3.up * .45f;
            plate.rotation = Quaternion.Euler(0f, (float)Play.Random.NextDouble() * 360f, 0f);
            Model model = Models.Get(Items.Of(food.Item).Model);
            if (model != null) Models.Spawn(model, plate);
            plates[food] = (plate, Time.time);
        }

        public override bool Offers(out Offer offer)
        {
            offer = default;
            if (fetched) return false;
            if (wilds.Touchable)
            {
                Vector3 back = wilds.Fox.At + Vector3.up * .32f;
                offer = new Offer { At = back, Words = "stroke the fox", Far = Play.Aim(back), Do = stroke };
                if (offer.Far < float.PositiveInfinity) return true;
            }
            if (feed == null) return false;
            // Behind everything else there is to do here.
            offer = new Offer { At = Before(), Words = feedWords, Far = 40f, Do = leave };
            return true;
        }

        private void Stroke()
        {
            Vector3 back = wilds.Fox.At + Vector3.up * .32f;
            IHands hands = Play.Get<IHands>();
            Action touch = Follows ? () => room.SendPart(0, SharedAnimals.Wish(AnimalWish.Stroke)) : (Action)wilds.Stroke;
            if (hands == null || !hands.Do("pet", back, touch)) touch();
        }

        // ---- the bear walks one home ----

        /// <summary>It grows dark, softly; one is laid in one's bed; the night passes. True while the animals wait.</summary>
        private bool Slumber(float step)
        {
            if (!fetched) return false;
            if (!carried)
            {
                Play.Walker.Rooted = true;
                dark = Mathf.MoveTowards(dark, 1f, step / Darkens);
                if (dark < 1f) return false;
                carried = true;
                Play.Walker.Rooted = false;
                ToBed();
                // With friends about, the night is not one walker's to pass.
                if (Company)
                {
                    fetched = carried = false;
                    dark = 0f;
                    Tell("The bear walked you home", 4.5f, .8f);
                    return false;
                }
                sleptAt = Time.time;
                Play.Studio.GoToSleep();
                return true;
            }
            if (Play.Studio.Asleep) return true;
            // Awake again: this is the first moment of the morning.
            fetched = carried = false;
            dark = 0f;
            sleptAt = -1f;
            wilds.Clear();
            Tell("The bear walked you home", 4.5f, .8f);
            return false;
        }

        private void ToBed()
        {
            ICabin cabin = Play.Get<ICabin>();
            if (cabin == null)
            {
                Vector3 door = wilds.Footing.HasHome ? wilds.Footing.OfHome(4.7f, 0f, -1.6f) : Play.Walker.Position;
                door.y = Play.World.Height(door.x, door.z);
                Play.Walker.Put(door, Play.Walker.Yaw, 0f, false);
                return;
            }
            foreach (StationAt station in cabin.Stations)
            {
                if (station.Kind != "sleep") continue;
                Play.Walker.Put(station.At, station.Yaw, 0f, false);
                return;
            }
            Play.Walker.Put(cabin.Out(new Vector3(2.9f, .6f, 2f)), cabin.Yaw - 90f, 0f, false);
        }

        public override void Draw()
        {
            float veil = dark;
            // The screen's own dark takes over when it is full.
            if (sleptAt >= 0f && Time.time - sleptAt >= FallAsleep) veil = 0f;
            if (veil <= 0f) return;
            Ui.Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(.02f, .02f, .06f, Mathf.SmoothStep(0f, 1f, veil)));
        }

        // ---- kept ----

        public override void Write(BinaryWriter to)
        {
            to.Write((byte)1);
            to.Write(metDay);
            to.Write(met);
        }

        public override void Read(BinaryReader from)
        {
            if (from.ReadByte() != 1) return;
            metDay = from.ReadInt32();
            met = from.ReadInt32();
        }
    }
}
