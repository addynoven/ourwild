using UnityEngine;

namespace Wildbrush.Explore
{
    /// <summary>How a thing sits in the hand.</summary>
    public enum Carry
    {
        /// <summary>An axe: along the fist, its blade away from the eye.</summary>
        Haft,
        /// <summary>A fishing rod: along the fist, held near the butt.</summary>
        Rod,
        /// <summary>A lantern: hangs under the fist and swings.</summary>
        Hang,
        /// <summary>A mug: upright, and tilts with the hand.</summary>
        Upright,
        /// <summary>A compass: flat in the hand, tipped towards the eye.</summary>
        Dial,
        /// <summary>A map: between both hands, facing the eye.</summary>
        Sheet,
        /// <summary>A bowl or a plate: beside the fist, level, and tilted to the mouth.</summary>
        Dish,
        /// <summary>A log: along the fist, held by its middle.</summary>
        Log
    }

    /// <summary>What the arms do in this frame. Made by whoever knows the rules, shown by <see cref="WalkerBody"/>.</summary>
    public struct HandPose
    {
        /// <summary>The thing in the hand, a name given to <see cref="WalkerBody.Item(string,GameObject,Bounds,Carry,string[],float)"/>; null for none.</summary>
        public string Item;
        /// <summary>0: the arms hang by the body, out of sight unless one looks down. 1: before the eye.</summary>
        public float Raised;
        /// <summary>The action done now, names in order of liking; null for none.</summary>
        public string[] Act;
        /// <summary>Seconds into that action, and how much of it shows, 0 to 1.</summary>
        public float ActTime, ActWeight;
        /// <summary>The thing has left the hand: it is not seen any more.</summary>
        public bool LetGo;
        /// <summary>Moved and turned as the eye sees it: metres right, up and ahead; degrees down, right and roll.</summary>
        public Vector3 Offset, Turn;
        /// <summary>What hangs from the hand: degrees out of the plumb, forward and to the right.</summary>
        public Vector2 Swing;
        /// <summary>A rod only: how far its line bends it, 0 to 1, and the point in the world it pulls towards. A compass's needle points there.</summary>
        public float Bend;
        public Vector3 Towards;
        /// <summary>The arms belong to what one sits in (hands on a wheel): they stand as this is turned, about the eye, however one looks round.</summary>
        public Quaternion? Held;
    }
}
