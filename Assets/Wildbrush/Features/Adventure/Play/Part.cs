using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Wildbrush.Adventure.Play
{
    /// <summary>What E would do here.</summary>
    public struct Offer
    {
        /// <summary>Where the thing is, for the small dot.</summary>
        public Vector3 At;
        /// <summary>The deed in small letters: "pick berries".</summary>
        public string Words;
        public Action Do;
        /// <summary>How well it is aimed at, less is better: use <see cref="AdventurePlay.Aim"/>.</summary>
        public float Far;
        /// <summary>Done from the seat of a boat. Every other offer waits till one is out: E stays "get out".</summary>
        public bool Afloat;
    }

    /// <summary>
    /// One part of the adventure in files of its own: fishing, the cabin, the bear. It is made when an
    /// adventure begins. Whatever goes wrong in a part is written to the log and that part is left out from
    /// then on: it never takes the others with it. Every method may be left as it is.
    /// </summary>
    public abstract class Part
    {
        /// <summary>The host: world, walker, hands, state, and the way to other parts. Set before Begin.</summary>
        public AdventurePlay Play { get; internal set; }
        public string Name { get; internal set; }
        internal bool Off;

        /// <summary>Once, in order of <see cref="Parts.Add"/>. <see cref="Read"/> came before, if there was a save.</summary>
        public virtual void Begin() { }
        /// <summary>Once a frame on foot. Not under a page, not asleep.</summary>
        public virtual void Tick(float step) { }
        /// <summary>From OnGUI, over the world and under pages. Only through Studio/Ui.</summary>
        public virtual void Draw() { }
        /// <summary>Is there something to do with E here? The best aimed of all parts wins.</summary>
        public virtual bool Offers(out Offer offer)
        {
            offer = default;
            return false;
        }
        /// <summary>Anything that happened in any part (see docs/adventure-code.md for the words).</summary>
        public virtual void Heard(in Happening what) { }
        /// <summary>What is not in the state: kept as the world's block "part." and the name. Nothing written, no block.</summary>
        public virtual void Write(BinaryWriter to) { }
        public virtual void Read(BinaryReader from) { }
        /// <summary>The adventure is left: destroy what was made.</summary>
        public virtual void End() { }
    }

    /// <summary>
    /// All parts there are. Each adds itself from its own file, so that no two people edit the same one:
    /// <code>[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    /// private static void Join() => Parts.Add("fishing", 50, () => new Fishing());</code>
    /// </summary>
    public static class Parts
    {
        private static readonly SortedDictionary<(int, string), Func<Part>> all = new SortedDictionary<(int, string), Func<Part>>();
        /// <summary>Names of parts to leave out: <c>-without fishing,caves</c>.</summary>
        public static readonly HashSet<string> Without = new HashSet<string>(StringComparer.Ordinal);

        /// <param name="order">Lower begins and ticks first. Hands 10, cabin 20, caves 25, plants 30, animals 40,
        /// places 26, deeds like fishing 50, days 60, story 70, sounds 80, screens 90.</param>
        public static void Add(string name, int order, Func<Part> make) => all[(order, name)] = make;

        /// <summary>
        /// The part with what was saved of it. One whose block is broken or from another time begins anew: without
        /// the cabin or the hands nobody could play on.
        /// </summary>
        internal static Part Read(Part part, byte[] block)
        {
            try
            {
                part.Read(new BinaryReader(new MemoryStream(block)));
                return part;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"adventure part {part.Name} begins anew, what was kept of it cannot be read: {e.Message}");
                foreach (KeyValuePair<(int, string name), Func<Part>> pair in all)
                    if (pair.Key.name == part.Name)
                    {
                        Part fresh = pair.Value();
                        fresh.Name = part.Name;
                        return fresh;
                    }
                return part;
            }
        }

        internal static List<Part> Make()
        {
            var made = new List<Part>();
            foreach (KeyValuePair<(int, string name), Func<Part>> pair in all)
            {
                if (Without.Contains(pair.Key.name)) continue;
                try
                {
                    Part part = pair.Value();
                    part.Name = pair.Key.name;
                    made.Add(part);
                }
                catch (Exception e) { Debug.LogException(e); }
            }
            return made;
        }
    }

    /// <summary>Something that happened: "gained" "wood" 2, "built" "kitchen_1", "caught" "pike"...</summary>
    public readonly struct Happening
    {
        public readonly string What, Which;
        public readonly float Amount;
        public readonly Vector3 At;

        public Happening(string what, string which, float amount, Vector3 at)
        {
            What = what;
            Which = which;
            Amount = amount;
            At = at;
        }
    }
}
