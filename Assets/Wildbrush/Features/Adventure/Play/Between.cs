using System;
using UnityEngine;

namespace Wildbrush.Adventure.Play
{
    // What parts may ask of each other: AdventurePlay.Get<ICabin>(). Null while that part is left out, so
    // always ask with "?.". Need more? Add a method here with a body ("default interface" is not used: tell the
    // coordinator), never reach into another part's class.

    /// <summary>The player's own hands (order 10).</summary>
    public interface IHands
    {
        /// <summary>The tool in the hand, an item id, or null.</summary>
        string Held { get; }
        void Hold(string item);
        /// <summary>Busy with a deed: no other can begin.</summary>
        bool Busy { get; }
        /// <summary>
        /// Do this with the hands: "pickup", "chop", "castrod", "reelrod", "warmhands", "opendoor", "drink",
        /// "readmap", "water", "mine". <paramref name="touch"/> runs when the hand meets the thing,
        /// <paramref name="done"/> when it is over. False when busy.
        /// </summary>
        bool Do(string deed, Vector3 at, Action touch = null, Action done = null);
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
        /// <summary>0 while the room is not there, else its step 1 to 3. Rooms: main, kitchen, workshop,
        /// greenhouse, bedroom, reading, deck.</summary>
        int Step(string room);
        /// <summary>Where one stands to work: false while it is not there yet.</summary>
        bool Station(Station station, out Vector3 at);
        /// <summary>A named spot of a room's plan ("bed_1", "bench"), in the world.</summary>
        bool Spot(string room, string name, out Vector3 at, out float yaw);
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
        /// <summary>The nearest of this kind within this far.</summary>
        bool Nearest(string item, Vector3 from, float within, out Vector3 at);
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

    /// <summary>Pages of the adventure by name: "bag", "craft", "store", "build", "book", "letter" (order 90).</summary>
    public interface IScreens
    {
        /// <summary><paramref name="about"/>: a Station for craft, an item or entry id for others.</summary>
        void Open(string page, object about = null);
    }
}
