using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// A maker's cards on foot: the post with what it asks, the faint shape of the coming thing, what lies
    /// about, giving with E, and the building of it. A world without cards shows nothing of this.
    /// </summary>
    public sealed class CardsPart : Part
    {
        private const float Near = 90f, RiseTime = 1.8f, DustTime = 2.2f, ShrinkTime = .35f, ReadAt = 14f;
        private const int Puffs = 14;
        private static readonly Color Warm = new Color(1f, .68f, .36f);

        private sealed class Built
        {
            public CardStep Step;
            public CardThing Thing;
            public GameObject Seen;
            public PlanBuilding Solid;
            public Vector3 At;
            public float Scale, Age;
        }

        private sealed class Post
        {
            public MakerCard Card;
            public GameObject Root, Ghost;
            public CardStep GhostOf;
            public readonly List<Built> Standing = new List<Built>();
            public Vector3 At;
            /// <summary>The words over the post, made when something changes.</summary>
            public string Name, Count, Words;
            public readonly List<(string item, string count)> Asks = new List<(string, string)>();
        }

        private sealed class Lying
        {
            public CardFind Find;
            public GameObject Root;
            public Vector3 At;
            public string Words;
            public float Shown;
        }

        private sealed class Dust
        {
            public Transform Seen;
            public Vector3 From, Way;
            public float Age;
        }

        private readonly CardProgress progress = new CardProgress();
        private readonly List<Post> posts = new List<Post>();
        private readonly List<Lying> lying = new List<Lying>();
        private readonly List<Dust> dust = new List<Dust>();
        private readonly List<Built> leaving = new List<Built>();
        private CardBook book = new CardBook();
        private Transform root;
        private float look;

        public override void End() => CardsPage.Trying = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join() => Parts.Add("cards", 85, () => new CardsPart());

        public override void Write(BinaryWriter to)
        {
            if (progress.Any) progress.Write(to);
        }

        public override void Read(BinaryReader from)
        {
            // A broken block starts the cards over; it never takes the cards away.
            try { progress.Read(from); }
            catch (System.Exception e) when (e is IOException || e is InvalidDataException) { Debug.LogWarning("card progress not read: " + e.Message); }
        }

        public override void Begin()
        {
            book = CardShelf.Load(Play.World, CardShelf.Folder);
            if (book.Cards.Count + book.Finds.Count == 0) return;
            root = new GameObject("Cards").transform;
            root.SetParent(Play.Root, false);
            foreach (MakerCard card in book.Cards)
            {
                var post = new Post { Card = card, At = new Vector3(card.X, Play.World.Height(card.X, card.Z), card.Z), Name = card.Name };
                post.Root = new GameObject("post");
                post.Root.transform.SetParent(root, false);
                post.Root.transform.position = post.At;
                GameObject sign = CardLooks.Held(Models.Get("Signpost") ?? Models.Get("Crate"), post.Root.transform);
                if (sign != null) sign.transform.localScale = Vector3.one * .6f;
                posts.Add(post);
                // What stood already stands at once, without dust.
                foreach (CardStep step in progress.Standing(card)) post.Standing.Add(Raise(step, RiseTime));
                Refresh(post);
            }
            foreach (CardFind find in book.Finds)
            {
                if (!Items.Known(find.Item)) continue;
                var one = new Lying
                {
                    Find = find, At = new Vector3(find.X, Play.World.Height(find.X, find.Z), find.Z),
                    Words = "pick up " + Items.Of(find.Item).Name.ToLowerInvariant()
                };
                one.Root = new GameObject("find " + find.Item);
                one.Root.transform.SetParent(root, false);
                one.Root.transform.position = one.At;
                Model model = Models.Get(Items.Of(find.Item).Model);
                for (int i = 0; model != null && i < Mathf.Min(3, find.Count); i++)
                {
                    Transform copy = CardLooks.Held(model, one.Root.transform).transform;
                    copy.localPosition = new Vector3(i == 1 ? .22f : i == 2 ? -.12f : 0f, .02f, i == 2 ? .2f : 0f);
                    copy.localRotation = Quaternion.Euler(0f, find.Id * 67 + i * 120, 0f);
                }
                one.Shown = progress.Lies(find, Play.State.Day) ? 1f : 0f;
                one.Root.SetActive(one.Shown > 0f);
                lying.Add(one);
            }
        }

        private Built Raise(CardStep step, float age)
        {
            CardThing thing = CardThings.Of(step.Thing);
            var built = new Built { Step = step, Thing = thing, At = CardLooks.Stand(Play.World, thing, step.X, step.Z, step.Yaw), Age = age, Scale = thing?.Scale ?? 1f };
            built.Seen = CardLooks.Thing(thing, root);
            if (built.Seen != null) built.Seen.transform.SetPositionAndRotation(built.At, Quaternion.Euler(0f, step.Yaw, 0f));
            built.Solid = CardLooks.Solid(thing, built.At, step.Yaw);
            if (built.Solid != null) Play.Walker.Add(built.Solid);
            return built;
        }

        /// <summary>The words over the post and the faint shape, after something changed.</summary>
        private void Refresh(Post post)
        {
            post.Asks.Clear();
            CardStep step = progress.Next(post.Card);
            // The faint shape stays as it is while its step is the one wanted: nothing blinks when one gives.
            bool fresh = step != post.GhostOf;
            if (fresh && post.Ghost != null) Object.Destroy(post.Ghost);
            post.GhostOf = step;
            if (step == null)
            {
                post.Count = "done";
                post.Words = null;
                return;
            }
            CardThing thing = CardThings.Of(step.Thing);
            if (fresh) post.Ghost = CardLooks.Ghost(thing, root);
            if (fresh && post.Ghost != null)
                post.Ghost.transform.SetPositionAndRotation(CardLooks.Stand(Play.World, thing, step.X, step.Z, step.Yaw), Quaternion.Euler(0f, step.Yaw, 0f));
            foreach (Need need in step.Needs)
                if (Items.Known(need.Item))
                    post.Asks.Add((need.Item, Mathf.Min(need.Count, progress.Given(post.Card, need.Item)) + "/" + need.Count));
            (int had, int all) = progress.Count(book, post.Card);
            MakerCard first = progress.WaitsFor(book, post.Card);
            post.Count = all == 0 ? "ready" : had + " of " + all + (first != null ? "  ·  first " + first.Name : "");
            post.Words = "give to " + post.Card.Name;
        }

        public override bool Offers(out Offer offer)
        {
            offer = new Offer { Far = float.PositiveInfinity };
            Post post = null;
            Lying found = null;
            foreach (Post one in posts)
            {
                if (one.Words == null) continue;
                float far = Play.Aim(one.At + Vector3.up * .8f);
                if (far >= offer.Far) continue;
                offer.Far = far;
                post = one;
            }
            foreach (Lying one in lying)
            {
                if (one.Shown <= 0f || !progress.Lies(one.Find, Play.State.Day)) continue;
                float far = Play.Aim(one.At + Vector3.up * .15f);
                if (far >= offer.Far) continue;
                offer.Far = far;
                found = one;
            }
            // What to do is made only for the one aimed at, not for every mark every frame.
            if (found != null) Fill(ref offer, found);
            else if (post != null) Fill(ref offer, post);
            return offer.Do != null;
        }

        private void Fill(ref Offer offer, Lying one)
        {
            offer.At = one.At + Vector3.up * .15f;
            offer.Words = one.Words;
            offer.Do = () => Pick(one);
        }

        private void Fill(ref Offer offer, Post post)
        {
            offer.At = post.At + Vector3.up * .8f;
            offer.Words = post.Words;
            offer.Do = () => Hand(post);
        }

        private void Pick(Lying one)
        {
            void Take()
            {
                if (!progress.Lies(one.Find, Play.State.Day)) return;
                // What does not fit is lost to nobody: it stays lying until there is room for all of it.
                if (Play.Me.Bag.Room(one.Find.Item) < one.Find.Count)
                {
                    Play.Say("The bag is full");
                    return;
                }
                progress.Take(one.Find, Play.State.Day);
                Play.Gain(one.Find.Item, one.Find.Count, one.At);
                Play.Say(one.Find.Count + " " + Items.Of(one.Find.Item).Name.ToLowerInvariant());
            }
            IHands hands = Play.Get<IHands>();
            if (hands == null) Take();
            else hands.Do("pickup", one.At, Take);
        }

        private void Hand(Post post)
        {
            void Give()
            {
                int moved = progress.Give(post.Card, Play.Me.Bag);
                if (Build(post))
                {
                    // A card that only waited for this one follows.
                    for (bool again = true; again;)
                    {
                        again = false;
                        foreach (Post other in posts)
                        {
                            CardStep step = progress.Next(other.Card);
                            if (step != null && step.After != 0 && Build(other)) again = true;
                        }
                    }
                }
                else Play.Say(moved > 0 ? "That goes in" : progress.WaitsFor(book, post.Card) != null ? "This one waits its turn" : "Nothing for this in the bag yet");
                foreach (Post each in posts) Refresh(each);
                Play.Studio.KeepSoon();
            }
            IHands hands = Play.Get<IHands>();
            if (hands == null) Give();
            else hands.Do("pickup", post.At + Vector3.up * .8f, Give);
        }

        private bool Build(Post post)
        {
            if (!progress.TryBuild(book, post.Card)) return false;
            var keep = new HashSet<CardStep>(progress.Standing(post.Card));
            for (int i = post.Standing.Count - 1; i >= 0; i--)
            {
                Built old = post.Standing[i];
                if (keep.Contains(old.Step)) continue;
                old.Solid?.Set("it", null);
                // It sinks away under the dust while the new one rises.
                old.Age = 0f;
                if (old.Seen != null) leaving.Add(old);
                Cloud(old.At);
                post.Standing.RemoveAt(i);
            }
            CardStep step = post.Card.Steps[progress.Built(post.Card) - 1];
            Built made = Raise(step, 0f);
            post.Standing.Add(made);
            Cloud(made.At);
            Play.Say(progress.Done(post.Card) ? post.Card.Name + " is finished" : "There it stands");
            Play.Tell("built", "maker_" + post.Card.Id, 1f, made.At);
            return true;
        }

        private void Cloud(Vector3 at)
        {
            for (int i = 0; i < Puffs; i++)
            {
                float turn = i * Mathf.PI * 2f / Puffs, out_ = .5f + (float)Play.Random.NextDouble();
                var one = new Dust
                {
                    Seen = CardLooks.Puff(root).transform, From = at + new Vector3(Mathf.Cos(turn), .15f, Mathf.Sin(turn)) * .6f,
                    Way = new Vector3(Mathf.Cos(turn) * out_, .4f + (float)Play.Random.NextDouble() * .7f, Mathf.Sin(turn) * out_),
                    Age = -(float)Play.Random.NextDouble() * .3f
                };
                one.Seen.position = one.From;
                one.Seen.localScale = Vector3.zero;
                dust.Add(one);
            }
        }

        public override void Tick(float step)
        {
            // A walk begun on the maker's page: Tab leads back, as on any walk of the painter's.
            if (CardsPage.Trying && Play.Keys != null && Play.Keys.tabKey.wasPressedThisFrame) Play.Studio.Show(() => new CardsBackPage());
            if (root == null) return;
            foreach (Post post in posts)
                foreach (Built built in post.Standing)
                {
                    CardThing thing = built.Thing;
                    if (thing != null && thing.Shine > 0f && built.Seen != null && built.Seen.activeSelf)
                        Play.Lamps.Shine(built.At + Vector3.up * thing.ShineAt, Warm, thing.Shine, Mathf.Clamp01(built.Age / RiseTime), thing.Flame);
                    if (built.Age >= RiseTime || built.Seen == null) continue;
                    built.Age = Mathf.Min(RiseTime, built.Age + step);
                    float t = Mathf.SmoothStep(0f, 1f, built.Age / RiseTime);
                    built.Seen.transform.position = built.At + Vector3.down * ((1f - t) * .7f);
                    built.Seen.transform.localScale = Vector3.one * (built.Scale * Mathf.Lerp(.85f, 1f, t));
                }
            for (int i = leaving.Count - 1; i >= 0; i--)
            {
                Built old = leaving[i];
                old.Age += step;
                float t = Mathf.SmoothStep(0f, 1f, old.Age / RiseTime);
                old.Seen.transform.position = old.At + Vector3.down * (t * 1.2f);
                old.Seen.transform.localScale = Vector3.one * (old.Scale * Mathf.Lerp(1f, .4f, t));
                if (old.Age < RiseTime) continue;
                Object.Destroy(old.Seen);
                leaving.RemoveAt(i);
            }
            for (int i = dust.Count - 1; i >= 0; i--)
            {
                Dust one = dust[i];
                one.Age += step;
                if (one.Age >= DustTime)
                {
                    Object.Destroy(one.Seen.gameObject);
                    dust.RemoveAt(i);
                    continue;
                }
                float t = Mathf.Clamp01(one.Age / DustTime);
                one.Seen.position = one.From + one.Way * (1f - (1f - t) * (1f - t));
                one.Seen.localScale = Vector3.one * (Mathf.Sin(t * Mathf.PI) * .45f);
            }
            foreach (Lying one in lying)
            {
                float wanted = progress.Lies(one.Find, Play.State.Day) ? 1f : 0f;
                if (one.Shown == wanted) continue;
                one.Shown = Mathf.MoveTowards(one.Shown, wanted, step / ShrinkTime);
                one.Root.SetActive(one.Shown > 0f);
                one.Root.transform.localScale = Vector3.one * Mathf.SmoothStep(0f, 1f, one.Shown);
            }
            if ((look -= step) > 0f) return;
            look = .2f;
            Vector3 me = Play.Walker.Position;
            foreach (Post post in posts)
            {
                bool near = (post.At - me).sqrMagnitude < Near * Near;
                post.Root.SetActive(near);
                if (post.Ghost != null) post.Ghost.SetActive(near);
                foreach (Built built in post.Standing)
                    if (built.Seen != null) built.Seen.SetActive(near);
            }
            foreach (Lying one in lying) one.Root.SetActive(one.Shown > 0f && (one.At - me).sqrMagnitude < Near * Near);
        }

        public override void Draw()
        {
            if (Play.Studio.PageOpen) return;
            float size = Mathf.Max(13f, Screen.height / 55f);
            if (CardsPage.Trying) Ui.Label(new Rect(size * 1.5f, size, size * 20f, size * 1.5f), "Tab  back to painting", size * .9f, Ui.Cream, TextAnchor.MiddleLeft);
            foreach (Post post in posts)
            {
                Vector3 over = post.At + Vector3.up * 1.9f;
                float far = Vector3.Distance(over, Play.Camera.transform.position);
                if (far > ReadAt) continue;
                Vector3 on = Play.Camera.WorldToScreenPoint(over);
                if (on.z <= 0f) continue;
                Ui.Alpha = Mathf.Clamp01((ReadAt - far) / 4f);
                float x = on.x, y = Screen.height - on.y, icon = size * 2.2f, each = icon * 1.3f;
                Ui.Pool(new Rect(x - size * 8f, y - size * 4f, size * 16f, size * 8f), .55f);
                Ui.Name(new Rect(x - size * 10f, y - size * 2.6f, size * 20f, size * 1.6f), post.Name, size * 1.3f, Ui.Cream);
                float left = x - post.Asks.Count * each / 2f;
                for (int i = 0; i < post.Asks.Count; i++)
                {
                    var at = new Rect(left + i * each + (each - icon) / 2f, y - size * .8f, icon, icon);
                    Ui.Picture(at, CardLooks.Icon(post.Asks[i].item), Color.white);
                    Ui.Label(new Rect(at.x - size, at.yMax, at.width + size * 2f, size * 1.2f), post.Asks[i].count, size * .9f, Ui.Cream);
                }
                Ui.Label(new Rect(x - size * 10f, y + icon + size * .6f, size * 20f, size * 1.4f), post.Count, size, Ui.Gold);
                Ui.Alpha = 1f;
            }
        }
    }
}
