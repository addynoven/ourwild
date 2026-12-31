namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// A part that something happens to while nobody is in the valley (docs/adventure-valley.md, section 3).
    /// Good and neutral things only. Called once, before the first picture, in the game that comes first.
    /// </summary>
    public interface ITimeAway
    {
        /// <param name="hours">Game hours gone, at most 72.</param>
        /// <param name="dawns">How many mornings were among them.</param>
        void Pass(float hours, int dawns);
    }
}
