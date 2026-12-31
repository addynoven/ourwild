using System;
using System.Collections.Generic;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// One chapter of "The five lights". All it remembers are flags in <see cref="AdventureState.Known"/>, which
    /// only ever grow and are shared by friends as they are: <c>lights_1_lit</c>. What a chapter holds besides is
    /// this player's own (what is in the hand, what has been said).
    /// </summary>
    internal abstract class LightChapter
    {
        public readonly int Number;

        protected LightChapter(int number) => Number = number;

        protected string Flag(string what) => "lights_" + Number + "_" + what;
        protected bool Has(string what) => Play.State.Known.Contains(Flag(what));
        protected void Set(string what) => Play.State.Known.Add(Flag(what));

        protected AdventurePlay Play => Radio.Play;
        protected Lights Radio { get; private set; }

        /// <summary>Its lamp burns: the next one may begin.</summary>
        public bool Done => Has("lit");

        public void Join(Lights radio)
        {
            Radio = radio;
            Begin();
        }

        protected virtual void Begin() { }
        /// <summary>Once a frame while it is the chapter at hand, or for ever after for what it leaves behind.</summary>
        public abstract void Tick(float step);
        public virtual bool Offers(out Offer offer)
        {
            offer = default;
            return false;
        }
        public virtual void End() { }
    }

    /// <summary>
    /// "The five lights", in their order, a class each. A chapter comes up the day after the one before it, by the
    /// radio in the cabin, and waits till one answers. See docs/adventure-lights.md.
    /// 1 <see cref="LightOne"/>: the lighthouse. Oil, lens, light. Fog thinner everywhere.
    /// 2 <see cref="LightTwo"/>: the Ferry Light in the water. Chain on the landing, lit from the boat.
    /// 3 <see cref="LightThree"/>: the cave (or a ruin). Rope, two mirrors, a wick lit holding the lantern.
    /// 4 <see cref="LightFour"/>: the sunken village, at low water. The lamp under the bell.
    /// 5 <see cref="LightFive"/>: the long night. Trim the four in turn, light one's own; Ida comes home.
    /// </summary>
    internal static class Chapters
    {
        public static readonly IReadOnlyList<Func<LightChapter>> All = new Func<LightChapter>[]
        {
            () => new LightOne(),
            () => new LightTwo(),
            () => new LightThree(),
            () => new LightFour(),
            () => new LightFive(),
        };
    }
}
