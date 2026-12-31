using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    // A rope down a steep place: one holds and one climbs; alone one ties it to a tree first.
    public sealed partial class DeedsPart
    {
        private const string Tied = "deed.rope.";
        private const float Deep = 2.8f, ClimbSpeed = 1.1f;

        private readonly List<Plant> trees = new List<Plant>();
        private Transform ropeShown, tiedShown;
        private bool climbing;
        private Vector3 from, to;
        private float climbed;

        /// <summary>Is there a friend to hold it?</summary>
        internal bool Friends => room != null && room.HereCount > 1;
        /// <summary>One holds it, its end at <paramref name="end"/>, as at any steep place (the story's cave).</summary>
        internal void HoldRope(Vector3 end) => Hold(SharedDeed.Rope, 0, end);
        internal bool RopeHeld(Vector3 end) =>
            mine.Doing == SharedDeed.Rope && Vector3.Distance(new Vector3(mine.X, mine.Y, mine.Z), end) < 1f
            || HeldRope(out _, out Vector3 low) && Vector3.Distance(low, end) < 1f;
        internal Transform RopeShape(string name) => Shape(name, .035f, 0x9a7b4a);

        private void BeginRope()
        {
            ropeShown = Shape("Rope", .035f, 0x9a7b4a);
            tiedShown = Shape("TiedRope", .035f, 0x9a7b4a);
        }

        private Vector3 Ground(float x, float z) => new Vector3(x, Play.World.Height(x, z), z);

        private bool TiedRope(out Vector3 top, out Vector3 bottom)
        {
            top = bottom = default;
            if (Play.State.Number(Tied + "on") < 1) return false;
            top = Ground((float)Play.State.Number(Tied + "x"), (float)Play.State.Number(Tied + "z"));
            bottom = Ground((float)Play.State.Number(Tied + "bx"), (float)Play.State.Number(Tied + "bz"));
            return true;
        }

        /// <summary>A friend's held rope: its upper end is where they stand.</summary>
        private bool HeldRope(out Vector3 top, out Vector3 bottom)
        {
            top = bottom = default;
            for (int slot = 0; slot < 4; slot++)
            {
                Friend friend = Here(slot);
                if (friend == null || slot == room.Slot || theirs[slot].Doing != SharedDeed.Rope) continue;
                top = new Vector3(friend.X, friend.Y, friend.Z);
                bottom = new Vector3(theirs[slot].X, theirs[slot].Y, theirs[slot].Z);
                return true;
            }
            return false;
        }

        /// <summary>Does the land fall away ahead? Then where a rope would end.</summary>
        private bool Drop(out Vector3 bottom)
        {
            float yaw = Play.Walker.Yaw * Mathf.Deg2Rad;
            var ahead = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            for (float far = 1.5f; far <= 6f; far += .5f)
            {
                Vector3 at = Ground(Feet.x + ahead.x * far, Feet.z + ahead.z * far);
                if (at.y > Feet.y - Deep || at.y < WorldData.WaterLevel) continue;
                bottom = Ground(at.x + ahead.x * .6f, at.z + ahead.z * .6f);
                return true;
            }
            bottom = default;
            return false;
        }

        private bool OfferRope()
        {
            if (!OnFoot) return false;
            bool tied = TiedRope(out Vector3 top, out Vector3 bottom);
            // Not one that ends under the ground: climbing it would leave one on top of the hill.
            if (HeldRope(out Vector3 heldTop, out Vector3 heldBottom) && heldBottom.y > Play.World.Height(heldBottom.x, heldBottom.z) - 1.5f)
            {
                if (Vector3.Distance(Feet, heldTop) < RopeEnd) return Climb(heldTop, heldBottom, "climb down");
                if (Vector3.Distance(Feet, heldBottom) < RopeEnd) return Climb(heldBottom, heldTop, "climb up");
            }
            if (tied)
            {
                if (Vector3.Distance(Feet, bottom) < RopeEnd) return Climb(bottom, top, "climb up");
                if (Vector3.Distance(Feet, top) < RopeEnd)
                {
                    // Looking over the edge: down. Looking away from it: take it in.
                    float towards = Mathf.Atan2(bottom.x - top.x, bottom.z - top.z) * Mathf.Rad2Deg;
                    if (Mathf.Abs(Mathf.DeltaAngle(Play.Walker.Yaw, towards)) < 100f) return Climb(top, bottom, "climb down");
                    Offer("take the rope in", () => Play.State.Numbers[Tied + "on"] = 0);
                    return true;
                }
            }
            if (!Drop(out Vector3 end)) return false;
            if (Tree())
            {
                Vector3 here = Feet;
                Offer("tie the rope to the tree", () =>
                {
                    Play.State.Numbers[Tied + "x"] = here.x;
                    Play.State.Numbers[Tied + "z"] = here.z;
                    Play.State.Numbers[Tied + "bx"] = end.x;
                    Play.State.Numbers[Tied + "bz"] = end.z;
                    Play.State.Numbers[Tied + "on"] = 1;
                });
            }
            else if (room != null && room.HereCount > 1) Offer("hold the rope", () => Hold(SharedDeed.Rope, 0, end));
            else Offer("rope: needs a tree here", () => Play.Say("Stand by a tree at the edge and tie it there", 3f));
            return true;
        }

        private bool Tree()
        {
            trees.Clear();
            Scatter.Trees(Play.World, Feet.x - 4f, Feet.z - 4f, 8f, trees);
            foreach (Plant tree in trees)
                if ((tree.X - Feet.x) * (tree.X - Feet.x) + (tree.Z - Feet.z) * (tree.Z - Feet.z) < 3.5f * 3.5f)
                    return true;
            return false;
        }

        private bool Climb(Vector3 start, Vector3 end, string what)
        {
            Offer(what, () =>
            {
                from = start;
                to = end;
                climbed = 0f;
                climbing = true;
                Play.Walker.Rooted = true;
            });
            return true;
        }

        private void Ropes(float step)
        {
            // Once on the way one gets there, whatever the holder does.
            if (climbing)
            {
                climbed += step * ClimbSpeed / Mathf.Max(1f, Vector3.Distance(from, to));
                Vector3 at = Vector3.Lerp(from, to, climbed);
                at.y = Mathf.Max(at.y, Play.World.Height(at.x, at.z));
                Play.Walker.Put(at, Play.Walker.Yaw, Play.Walker.Pitch, false);
                if (climbed >= 1f)
                {
                    climbing = false;
                    Play.Walker.Rooted = false;
                }
            }
            bool own = mine.Doing == SharedDeed.Rope;
            Vector3 top = Feet, bottom = new Vector3(mine.X, mine.Y, mine.Z);
            bool held = own || HeldRope(out top, out bottom);
            Stretch(ropeShown, held, top + Vector3.up * .9f, bottom + Vector3.up * .1f);
            bool tied = TiedRope(out Vector3 high, out Vector3 low);
            Stretch(tiedShown, tied, high + Vector3.up * .5f, low + Vector3.up * .1f);
        }
    }
}
