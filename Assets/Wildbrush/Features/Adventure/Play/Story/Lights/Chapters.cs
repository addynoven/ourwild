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

    /// <summary>The chapters in their order. Two to five: a class each and a line here.</summary>
    internal static class Chapters
    {
        public static readonly IReadOnlyList<Func<LightChapter>> All = new Func<LightChapter>[]
        {
            () => new LightOne(),
            () => new LightTwo(),
            () => new LightThree(),
            // 4 and 5 follow.
        };
    }
}
