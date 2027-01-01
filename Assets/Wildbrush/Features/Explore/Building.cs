using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Explore
{
    /// <summary>
    /// The inside of a building one can walk into, as the walker needs it: what holds, what is in the way,
    /// and what E does. All points are world points. Cabins have their own fuller code in ExplorerCabins.
    /// </summary>
    public abstract class Building
    {
        /// <summary>The way it is turned, degrees: walls slide along this.</summary>
        public abstract float Yaw { get; }
        /// <summary>Under its roof and between its walls.</summary>
        public abstract bool Indoors(Vector3 feet);
        /// <summary>The floor or stair under this spot for feet at this height.</summary>
        public virtual float Support(float x, float z, float height) => float.NegativeInfinity;
        /// <summary>Is a body this wide, standing here, in a wall? <paramref name="leaving"/>: doors count as open.</summary>
        public virtual bool Blocked(Vector3 feet, float girth, bool leaving) => false;
        /// <summary>As high as the eye may go here.</summary>
        public virtual float CeilingAt(Vector3 feet) => float.PositiveInfinity;
        /// <summary>On the ground it takes up: no one is put down there from above.</summary>
        public virtual bool Covers(Vector3 at) => Indoors(at);
        /// <summary>Where the thing last offered by <see cref="Deed"/> is.</summary>
        public Vector3 Offer { get; protected set; }
        /// <summary>
        /// What E would do for a walker here, facing <paramref name="ahead"/>: the line to show and what to
        /// run. To sit or lie, call <see cref="Explorer.SitAt"/>.
        /// </summary>
        public virtual bool Deed(Explorer walker, Vector3 ahead, out string hint, out Action press)
        {
            hint = null;
            press = null;
            return false;
        }

        /// <summary>
        /// Is the land cut out or hollow here for feet at this height (a cave)? Then the land does not carry
        /// there and <paramref name="floor"/> does. It is always a real height: under rock it is the nearest floor,
        /// so that whoever asks never falls and never comes up through the hill.
        /// </summary>
        public virtual bool Hollow(float x, float z, float height, out float floor)
        {
            floor = 0f;
            return false;
        }

        /// <summary>
        /// The ground rule of the land: what carries at this spot for feet at this height. The floor of the first
        /// building that is hollow there, else the land itself.
        /// </summary>
        public static float Land(List<Building> all, float x, float z, float height, float land)
        {
            for (int i = 0; i < all.Count; i++)
                if (all[i].Hollow(x, z, height, out float floor))
                    return floor;
            return land;
        }

        /// <summary>The building that is this thing, or null for a thing one cannot enter.</summary>
        internal static Building Of(WorldData world, in Thing thing) =>
            thing.Kind == ThingKind.Lighthouse ? ExplorerLighthouse.Of(world, thing) : null;
    }

    public sealed partial class Explorer
    {
        private readonly List<Building> buildings = new List<Building>();
        private readonly HashSet<int> entered = new HashSet<int>();
        private int buildingsFrom = -1;

        /// <summary>The buildings among the world's things. Things do not change while one walks.</summary>
        private List<Building> Buildings
        {
            get
            {
                if (buildingsFrom == world.Things.Count) return buildings;
                buildingsFrom = world.Things.Count;
                buildings.Clear();
                entered.Clear();
                for (int i = 0; i < world.Things.Count; i++)
                {
                    Building b = Building.Of(world, world.Things[i]);
                    if (b == null) continue;
                    buildings.Add(b);
                    entered.Add(i);
                }
                return buildings;
            }
        }

        /// <summary>One more building that is not one of the world's things.</summary>
        public void Add(Building building)
        {
            _ = Buildings;
            buildings.Add(building);
        }

        /// <summary>
        /// Back on the floor one left, for buildings that were added after the walker came: without them only the
        /// land was there to stand on, under the floor or over the cave.
        /// </summary>
        public void Back(in Departure left)
        {
            if (left.Flying || Rowing > 0) return;
            Vector3 now = feet;
            feet = new Vector3(left.X, left.Y, left.Z);
            float held = Ground(left.X, left.Z, left.Y + .05f);
            var there = new Vector3(left.X, held, left.Z);
            bool floor = Hollowed(left.X, left.Z) || held > world.Height(left.X, left.Z) + .01f;
            // One may have left in the middle of a jump.
            if (floor && held < left.Y + .45f && held > left.Y - 1.5f && !InCabin(there, true)) Put(there, left.Yaw, left.Pitch, false);
            else feet = now;
        }

        /// <summary>The floor or deck of a building under a point at this height; minus infinity where only the land is.</summary>
        public float Floor(float x, float z, float height)
        {
            float best = float.NegativeInfinity;
            foreach (Building b in Buildings) best = Mathf.Max(best, b.Support(x, z, height));
            return best;
        }

        /// <summary>Is the walker's ground here a cave's floor and not the land? (The sea's depth does not count there.)</summary>
        public bool Hollowed(float x, float z)
        {
            List<Building> all = Buildings;
            for (int i = 0; i < all.Count; i++)
                if (all[i].Hollow(x, z, feet.y, out _))
                    return true;
            return false;
        }

        private bool BuildingDeed(out string hint, out Action press)
        {
            hint = null;
            press = null;
            if (Seated || Flying || Rowing > 0) return false;
            Vector3 ahead = Quaternion.Euler(0, Yaw, 0) * Vector3.forward;
            foreach (Building b in Buildings)
                if (b.Deed(this, ahead, out hint, out press))
                    return true;
            return false;
        }

        private bool BuildingOffer(out Vector3 at)
        {
            at = default;
            if (Seated || Flying || Rowing > 0) return false;
            Vector3 ahead = Quaternion.Euler(0, Yaw, 0) * Vector3.forward;
            foreach (Building b in Buildings)
                if (b.Deed(this, ahead, out _, out _))
                {
                    at = b.Offer;
                    return true;
                }
            return false;
        }

        /// <summary>What E would do in a building here, or null.</summary>
        public string BuildingHint => BuildingDeed(out string hint, out _) ? hint : null;

        /// <summary>Where the head rests of one lying in bed (under the eye), and which way the feet point.</summary>
        public Vector3 Pillow => seatEye + Vector3.down * .28f;
        public float PillowYaw => seatYaw;

        /// <summary>Settle into a seat at this eye point, facing this way; <paramref name="bed"/>: E then sleeps.</summary>
        public void SitAt(Vector3 eye, float yaw, float pitch, bool bed)
        {
            abed = bed;
            seatEye = eye;
            seatYaw = yaw;
            seatPitch = pitch;
            sat = 0f;
            Seated = true;
        }
    }
}
