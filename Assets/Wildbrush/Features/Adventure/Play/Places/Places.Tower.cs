using System.Collections.Generic;
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    // The radio tower: dead until three parts are found. Then a slow light at night, music in the cabin's radio,
    // and from up there one knows all places around.
    public sealed partial class Places
    {
        /// <summary>From the mended tower one learns of all places this near ("seen_" + index in State.Known).</summary>
        public const float Overlooks = 400f;
        private const string Mended = "tower", Radio = "radio";

        private static readonly string[] Listening =
        {
            "Far away, somebody plays the piano", "A voice reads the weather for places I have never heard of",
            "Only a soft hum. It is good company", "An old song. The needle jumps, and it goes on"
        };

        /// <summary>Where the radio stands: the tower, or the lighthouse of a map that has no tower.</summary>
        private Site tower;
        private Vector3 desk, beacon, lamp;
        private bool atDesk;
        private float alive;
        private int heard;

        private bool Alive => Play.State.Known.Contains(Mended);

        private void BeginTower()
        {
            tower = sites.Find(s => s.Place.Type == PlaceType.RadioTower) ?? sites.Find(s => s.Place.Type == PlaceType.Lighthouse);
            alive = Alive ? 1f : 0f;
            heard = Play.Random.Next(Listening.Length);
        }

        /// <summary>The points of the plan, once the tower stands. Without a plan one works at its foot.</summary>
        private void FindDesk()
        {
            if (atDesk || tower.Still == null || tower.Next <= tower.Scene.Pieces.Count) return;
            atDesk = true;
            bool real = tower.Place.Type == PlaceType.RadioTower;
            desk = real ? Out(tower, 1.2f, 1f, 2.4f, false) : Out(tower, Scene.RadioX, .75f, Scene.RadioZ, false);
            beacon = tower.At + Vector3.up * (real ? 38.2f : 0f);
            lamp = desk + Vector3.up;
            if (tower.Building == null) return;
            foreach (PlanPiece piece in Plan.Load(tower.Scene.Plan).Furniture)
                if (piece.Name == "desk")
                    desk = tower.Building.Out(new Vector3((piece.X0 + piece.X1) / 2f, piece.Y1 + .15f, (piece.Z0 + piece.Z1) / 2f));
            foreach ((string _, PlanPlace one) in tower.Building.Each(p => p.Lamps))
                if (one.Name == "beacon") beacon = one.At;
                else if (one.Name == "radio_lamp") lamp = one.At;
        }

        private void TickTower(float step)
        {
            if (tower == null) return;
            FindDesk();
            alive = Mathf.MoveTowards(alive, Alive ? 1f : 0f, step / 6f);
            if (alive <= 0f || !atDesk || tower.Far > 900f) return;
            float soft = Mathf.SmoothStep(0f, 1f, alive);
            if (Vector3.Distance(lamp, Play.Walker.Eye) < 40f) Play.Lamps.Shine(lamp, new Color(1f, .72f, .42f), 6f, 1.3f * soft);
            // The lighthouse has a light of its own.
            if (tower.Place.Type != PlaceType.RadioTower || !Play.Night) return;
            // Six seconds: slowly on, slowly off, and a rest in the dark.
            float beat = Mathf.Max(0f, Mathf.Sin(now * Mathf.PI * 2f / 6f));
            float glow = beat * beat * soft, far = Vector3.Distance(beacon, Play.Camera.transform.position);
            Star(beacon, glow * (1.1f + far * .012f), 0f);
            if (far < 70f) Play.Lamps.Shine(beacon, new Color(1f, .42f, .26f), 30f, 2.2f * glow);
        }

        private void OfferTower(Site site, ref Offer offer)
        {
            if (site != tower || !atDesk) return;
            float far = Play.Aim(desk, 2.4f);
            if (far >= offer.Far) return;
            bool ready = !Alive && Play.State.Have(Play.Me, "radio_part") >= AdventureState.TowerParts;
            offer = new Offer { At = desk, Far = far, Words = Alive ? "listen to the radio" : ready ? "mend the radio" : "look at the radio", Do = Alive ? Listen : ready ? Mend : LookAtRadio };
        }

        private void Listen() => Play.Say(Listening[heard++ % Listening.Length], 4f);

        private void LookAtRadio()
        {
            int missing = AdventureState.TowerParts - Play.State.Have(Play.Me, "radio_part");
            Play.Say(missing == 1 ? "One part is missing. The rest is only dust" : (missing == 2 ? "Two" : "Three") + " parts are missing. Somebody carried them off into the valley", 4.5f);
        }

        private void Mend()
        {
            var hands = Play.Get<IHands>();
            if (hands == null) Wake();
            else hands.Do("pickup", desk, null, Wake);
        }

        private void Wake()
        {
            if (!Play.State.MendTower(Play.Me)) return;
            Play.State.Known.Add(Radio);
            WorldData world = Play.World;
            for (int i = 0; i < world.Spots.Count; i++)
                if (Sees(tower.Place, world.Spots[i]))
                    Play.State.Known.Add("seen_" + i);
            Play.State.Note(Mended);
            // Not the name of a place type: it counts as a find, and the goals are looked at anew.
            Play.Tell("found", Mended, 1f, desk);
            Play.Say("A hum, a crackle, and then music. The whole valley lies below", 5.5f);
            Play.Studio.KeepSoon();
        }

        public static bool Sees(in MapPlace from, in MapPlace place)
        {
            float x = from.X - place.X, z = from.Z - place.Z;
            return place.Type != PlaceType.Start && x * x + z * z <= Overlooks * Overlooks;
        }
    }
}
