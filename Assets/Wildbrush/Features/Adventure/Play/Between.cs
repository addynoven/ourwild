using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wildbrush.Adventure.Play
{
    // What parts may ask of each other: AdventurePlay.Get<ICabin>(). Null while that part is left out, so
    // always ask with "?.". Need something else? Tell and hear it (AdventurePlay.Tell), or write to the
    // coordinator; never reach into another part's class.

    /// <summary>A part whose things go on while nobody is in a shared valley: good and neutral things only.</summary>
    public interface ITimeAway
    {
        /// <summary>So many game hours have passed, with this many mornings. The day and the clock are already on.</summary>
        void Pass(float hours, int dawns);
    }

    /// <summary>Somebody who has one's hands on a wheel (the old car).</summary>
    public interface IWheel
    {
        /// <summary>True while driving: how far the wheel is turned, -1 full left to 1 full right, and how the car stands.</summary>
        bool Holding(out float turn, out Quaternion car);
        /// <summary>Sits in the car, at the wheel or not.</summary>
        bool Aboard { get; }
        /// <summary>Sits in it and looks from outside: one's own hands and legs are not drawn then.</summary>
        bool Outside { get; }
        /// <summary>F pushes the car from where one stands: it is not the lantern's then.</summary>
        bool Pushes { get; }
    }

    /// <summary>The player's own hands (order 10).</summary>
    public interface IHands
    {
        /// <summary>The tool in the hand, an item id, or null.</summary>
        string Held { get; }
        void Hold(string item);
        /// <summary>Busy with a deed: no other can begin.</summary>
        bool Busy { get; }
        /// <summary>The deed being done, or null.</summary>
        string Doing { get; }
        /// <summary>
        /// Do this with the hands: "pickup", "chop", "castrod", "reelrod", "warmhands", "opendoor", "drink",
        /// "readmap", "water", "mine", "eat", "pet", "knock". <paramref name="touch"/> runs each time hand or blade meets the
        /// thing: once for most deeds, at every stroke for "chop" and "mine" (three, or two when strong),
        /// <paramref name="done"/> when it is over. False when busy.
        /// </summary>
        /// <param name="with">The item seen in the hand meanwhile, for "eat" and "drink": the meal's id.</param>
        bool Do(string deed, Vector3 at, Action touch = null, Action done = null, string with = null);
        /// <summary>The tip of the rod, or the hand.</summary>
        Vector3 Tip { get; }
    }

    /// <summary>The one cabin and its rooms (order 20).</summary>
    public interface ICabin
    {
        Vector3 At { get; }
        float Yaw { get; }
        /// <summary>From the metres of its plan to the world.</summary>
        Vector3 Out(Vector3 local);
        bool Inside { get; }
        /// <summary>0 while the room is not there, else its step 1 to 3. Rooms: kitchen, workshop, greenhouse,
        /// reading, bedroom, pier; "main" is always 1. It is State.Built that says so ("kitchen_2").</summary>
        int Step(string room);
        /// <summary>Everything one can work at that is there now, in world points (docs/adventure-parts.md, section 1).</summary>
        IReadOnlyList<StationAt> Stations { get; }
        /// <summary>When the one who lay down last wakes: 7, or 12 and 18 for a nap.</summary>
        float WakeHour { get; }
    }

    /// <summary>A place to work, in the world: stand at At, look along Yaw.</summary>
    public struct StationAt
    {
        /// <summary>cook, craft, plant, read, sleep, store, fish.</summary>
        public string Kind;
        public string Room, Name;
        public Vector3 At;
        public float Yaw;
        /// <summary>Greenhouse beds: where the plants stand.</summary>
        public Vector3[] Pots;
    }

    /// <summary>Caves (order 25).</summary>
    public interface ICaves
    {
        bool Inside { get; }
        /// <summary>0 at the mouth, 1 deep in: light, sound and weather fade by it.</summary>
        float Depth { get; }
    }

    /// <summary>What lies about to be taken (order 30).</summary>
    public interface IPlants
    {
        /// <summary>Put something down that can be picked up (a chopped log, a catch, a find).</summary>
        void Drop(string item, int count, Vector3 at);
        /// <summary>The nearest of this kind within this far. <paramref name="dropped"/>: only what was put down, not what grew.</summary>
        bool Nearest(string item, Vector3 from, float within, out Vector3 at, bool dropped = false);
        /// <summary>One of what was put down here is gone for good: an animal ate it. False: nothing of the kind lies here.</summary>
        bool Take(string item, Vector3 at);
    }

    /// <summary>The animals (order 40).</summary>
    public interface IAnimals
    {
        /// <summary>0 a stranger to 1 a friend.</summary>
        float Fox { get; }
        bool BearNear(out Vector3 at);
        /// <summary>Everything that hears it runs, or looks up.</summary>
        void Noise(Vector3 at, float loudness);
    }
}
