using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Land;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    // The rowing boat over land. Two hold it and walk; one alone drags it, slowly.
    public sealed partial class DeedsPart
    {
        private const float DragSpeed = .7f, DragRope = 2.6f, CarryRope = 3.4f;

        private readonly Dictionary<int, Vector3> boatKept = new Dictionary<int, Vector3>();
        private float boatIn;

        private static string Key(int boat, string what) => "deed.boat." + boat + "." + what;

        private void BeginBoats()
        {
            ThingsView.BoatHeight = BoatHeight;
            MoveBoats();
        }

        private bool IsBoat(int i) => i >= 0 && i < Play.World.Things.Count && Play.World.Things[i].Kind == ThingKind.Boat;

        /// <summary>Carried at the hands, dragged just over the ground, or lying on it; NaN: it floats as always.</summary>
        private float BoatHeight(int i, Thing boat)
        {
            float ground = Play.World.Height(boat.X, boat.Z);
            int hands = Holders(SharedDeed.Boat, i);
            if (hands == 0 && ground < WorldData.WaterLevel) return float.NaN;
            float up = hands >= 2 ? .75f : .12f;
            return Mathf.Max(WorldData.WaterLevel + .07f, ground + up);
        }

        private bool OfferBoat()
        {
            if (!OnFoot) return false;
            for (int i = 0; i < Play.World.Things.Count; i++)
            {
                Thing t = Play.World.Things[i];
                if (t.Kind != ThingKind.Boat || new Vector2(t.X - Feet.x, t.Z - Feet.z).sqrMagnitude > BoatNear * BoatNear) continue;
                int boat = i;
                Offer(Holders(SharedDeed.Boat, i) > 0 ? "take the other end" : "lift the boat", () =>
                {
                    Hold(SharedDeed.Boat, boat);
                    Play.Say(Holders(SharedDeed.Boat, boat) > 1 ? "Walk together" : "Heavy: alone you can only drag it", 2.5f);
                });
                return true;
            }
            return false;
        }

        private void Boats(float step)
        {
            // What the state says, for the boats nobody holds: a save, or where friends left one.
            if ((boatIn -= step) <= 0f)
            {
                boatIn = .5f;
                MoveBoats();
            }
            if (mine.Doing == SharedDeed.Boat && !IsBoat(mine.Thing)) LetGo();
            bool keep = (keepIn -= step) <= 0f;
            if (keep) keepIn = .5f;
            // Every held boat moves in every game, so those who look on see it go, and the host keeps where it is.
            if (mine.Doing == SharedDeed.Boat) Carry(mine.Thing, step, keep);
            for (int slot = 0; slot < 4; slot++)
                if (Here(slot) != null && slot != room.Slot && theirs[slot].Doing == SharedDeed.Boat && IsBoat(theirs[slot].Thing)
                    && !(mine.Doing == SharedDeed.Boat && mine.Thing == theirs[slot].Thing))
                    Carry(theirs[slot].Thing, step, keep);
        }

        private void Carry(int i, float step, bool keep)
        {
            Thing boat = Play.World.Things[i];
            int hands = Holders(SharedDeed.Boat, i);
            if (hands == 0) return;
            bool own = mine.Doing == SharedDeed.Boat && mine.Thing == i;
            var at = new Vector2(boat.X, boat.Z);
            if (hands >= 2)
            {
                Vector3 first = holders[0].at, second = holders[1].at;
                at = new Vector2((first.x + second.x) * .5f, (first.z + second.z) * .5f);
                if ((second - first).sqrMagnitude > .25f) boat.Yaw = Mathf.Atan2(second.x - first.x, second.z - first.z) * Mathf.Rad2Deg;
            }
            else
            {
                var me = new Vector2(holders[0].at.x, holders[0].at.z);
                Vector2 off = me - at;
                if (off.magnitude > 1.9f)
                {
                    boat.Yaw = Mathf.MoveTowardsAngle(boat.Yaw, Mathf.Atan2(off.x, off.y) * Mathf.Rad2Deg, 50f * step);
                    at = Vector2.MoveTowards(at, me - off.normalized * 1.9f, DragSpeed * step);
                }
            }
            boat.X = at.x;
            boat.Z = at.y;
            Play.World.Things[i] = boat;
            if (own) Tether(at, hands >= 2 ? CarryRope : DragRope);
            if (keep) KeepBoat(i);
        }

        /// <summary>One cannot walk off with a hand on it: that is what makes dragging slow.</summary>
        private void Tether(Vector2 at, float most)
        {
            var off = new Vector2(Feet.x - at.x, Feet.z - at.y);
            if (off.magnitude <= most) return;
            Vector2 held = at + off.normalized * most;
            Play.Walker.Put(new Vector3(held.x, Feet.y, held.y), Play.Walker.Yaw, Play.Walker.Pitch, false);
        }

        private void KeepBoat(int i)
        {
            if (Follows || !IsBoat(i)) return;
            Thing boat = Play.World.Things[i];
            Play.State.Numbers[Key(i, "x")] = boat.X;
            Play.State.Numbers[Key(i, "z")] = boat.Z;
            Play.State.Numbers[Key(i, "yaw")] = boat.Yaw;
            boatKept[i] = new Vector3(boat.X, boat.Yaw, boat.Z);
        }

        private void MoveBoats()
        {
            for (int i = 0; i < Play.World.Things.Count; i++)
            {
                if (!IsBoat(i) || !Play.State.Numbers.ContainsKey(Key(i, "x"))) continue;
                var said = new Vector3((float)Play.State.Number(Key(i, "x")), (float)Play.State.Number(Key(i, "yaw")), (float)Play.State.Number(Key(i, "z")));
                // Only news moves it: since then it may have been rowed.
                if (boatKept.TryGetValue(i, out Vector3 was) && was == said || Holders(SharedDeed.Boat, i) > 0 || Play.Walker.Rowing == i + 1) continue;
                boatKept[i] = said;
                Thing boat = Play.World.Things[i];
                boat.X = said.x;
                boat.Yaw = said.y;
                boat.Z = said.z;
                Play.World.Things[i] = boat;
            }
        }
    }
}
