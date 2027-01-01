using System.Collections.Generic;
using UnityEngine;

namespace Wildbrush.Adventure.Play.Wild
{
    // Playing together: the host's animals are the true ones; a guest's only look like them.
    internal sealed partial class AnimalsPart : IJoinsRoom
    {
        private const float SendEvery = .25f, Untouched = .2f;

        private TogetherSession room;
        private SharedAnimals shared;
        private readonly List<SharedNews> outgoing = new List<SharedNews>(), incoming = new List<SharedNews>();
        private readonly List<Vector3> players = new List<Vector3>(4);
        private readonly Vector3[] friendWas = new Vector3[4];
        private readonly float[] friendSpeed = new float[4];
        private readonly bool[] friendLow = new bool[4];
        private float sendIn, untouched;
        private bool mirrored, lowTold;

        /// <summary>A guest: the animals are the host's.</summary>
        private bool Follows => room != null && !room.IsHost;
        private bool Company => room != null && room.HereCount > 1;
        private int Slot => room?.Slot ?? 0;

        public void Join(TogetherSession session)
        {
            room = session;
            shared = new SharedAnimals();
            mirrored = lowTold = false;
            session.Stepped += Stepped;
            session.Part += Received;
            session.Moved += Moved;
        }

        /// <summary>The lead moved: the animals are this game's to think about now, or no longer.</summary>
        private void Moved()
        {
            sendIn = 0f;
            lowTold = false;
            outgoing.Clear();
            if (wilds == null || Follows || !mirrored) return;
            mirrored = false;
            wilds.TakeOver(Me(0f));
        }

        /// <summary>The room is over: the animals are one's own again.</summary>
        private void Parted()
        {
            if (room == null || room.Phase != TogetherPhase.Over) return;
            room.Stepped -= Stepped;
            room.Part -= Received;
            room.Moved -= Moved;
            room = null;
            wilds.Others.Clear();
            if (mirrored) wilds.Clear();
            mirrored = false;
        }

        private void Stepped(float step)
        {
            if (wilds == null) return;
            if (Follows)
            {
                bool low = Low();
                if (low == lowTold) return;
                lowTold = low;
                room.SendPart(0, SharedAnimals.Wish(AnimalWish.Crouch, amount: low ? 1f : 0f));
                return;
            }
            Friends_(step);
            if (!Company) return;
            // Under a page or asleep the part does not tick: the friends' forest goes on all the same.
            if ((untouched += step) > Untouched)
            {
                wilds.Hour = Play.Hour;
                wilds.Tick(step, wilds.Walker);
                Keep_();
                wilds.News.Clear();
            }
            if ((sendIn += step) < SendEvery) return;
            sendIn = 0f;
            players.Clear();
            players.Add(Play.Walker.Position);
            foreach (Walker other in wilds.Others) players.Add(other.At);
            room.SendPart(-1, shared.Write(wilds, players, System.Array.Empty<SharedNews>()));
            if (outgoing.Count > 0) room.SendPart(-1, SharedAnimals.News(outgoing));
            outgoing.Clear();
        }

        /// <summary>The host: the friends as the animals notice them.</summary>
        private void Friends_(float step)
        {
            wilds.Others.Clear();
            foreach (Friend friend in room.Friends)
            {
                if (!friend.Here || !friend.Seen) continue;
                int slot = friend.Slot;
                var at = new Vector3(friend.X, friend.Y, friend.Z);
                float now = step > 0f ? new Vector2(at.x - friendWas[slot].x, at.z - friendWas[slot].z).magnitude / step : 0f;
                friendWas[slot] = at;
                friendSpeed[slot] = Mathf.Lerp(friendSpeed[slot], Mathf.Min(now, 9f), 1f - Mathf.Exp(-7f * step));
                wilds.Others.Add(new Walker
                {
                    Slot = slot, At = at, Yaw = friend.Yaw, Speed = friendSpeed[slot], Low = friendLow[slot],
                    Away = (friend.Flags & TogetherFlags.Inside) != 0,
                });
            }
        }

        /// <summary>The host: what was just heard or seen goes to the friends with the next word.</summary>
        private void Keep_()
        {
            if (!Company || Follows) return;
            foreach ((string what, Beast who, Vector3 at) in wilds.News)
                if (outgoing.Count < 32)
                    outgoing.Add(new SharedNews { What = what, Id = who.Id, With = who.With, Species = who.Species, At = at });
        }

        private void Received(int from, byte[] payload)
        {
            if (wilds == null) return;
            if (!Follows)
            {
                if (!SharedAnimals.TryWish(payload, out AnimalWish wish, out string item, out Vector3 at, out float amount)) return;
                switch (wish)
                {
                    case AnimalWish.Noise: wilds.Noise(at, amount); break;
                    case AnimalWish.Food when System.Array.IndexOf(eatable, item) >= 0: wilds.Foods.Add(new Food { Item = item, At = at }); break;
                    case AnimalWish.Stroke: wilds.Stroke(); break;
                    case AnimalWish.Crouch: friendLow[from & 3] = amount > .5f; break;
                }
                return;
            }
            // The server passes this kind from anybody; only who leads has animals to tell of.
            if (from != room.Lead) return;
            incoming.Clear();
            if (mirrored && SharedAnimals.ReadNews(payload, incoming))
            {
                Happened();
                return;
            }
            if (payload[0] != SharedKind.Animals) return;
            if (!mirrored)
            {
                shared = new SharedAnimals();
                wilds.Clear();
                mirrored = true;
            }
            incoming.Clear();
            if (!shared.Read(payload, wilds, incoming)) return;
            wilds.Mirrored();
            Happened();
        }

        private void Happened()
        {
            foreach (SharedNews news in incoming)
            {
                Beast who = shared.Of(news.Id) ?? new Beast { Species = news.Species, Nature = Nature.Of(news.Species), At = news.At };
                who.With = news.With;
                if (wilds.News.Count < 32) wilds.News.Add((news.What, who, news.At));
            }
        }
    }
}
