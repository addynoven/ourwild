using Wildbrush.Adventure.Play.Wild;

namespace Wildbrush.Adventure.Play
{
    /// <summary>A part that shares in its own way, not as a list of things.</summary>
    internal interface IJoinsRoom
    {
        void Join(TogetherSession session);
    }

    /// <summary>Puts the parts of an adventure into a room. Alone this is never called.</summary>
    internal static class SharedParts
    {
        public static void Join(TogetherSession session, AdventurePlay play)
        {
            // The order says which list is which: the same in every game.
            new SharedThings(session, play.Get<Gathering>()?.Shares, play.Get<Craft>()?.Shares);
            play.Get<AnimalsPart>()?.Join(session);
            (play.Get<Fishing>() as IJoinsRoom)?.Join(session);
            (play.Get<CarPart>() as IJoinsRoom)?.Join(session);
        }
    }
}
