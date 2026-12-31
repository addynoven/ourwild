using System.Collections.Generic;

namespace Wildbrush.Adventure.Play.Wild
{
    /// <summary>For the daily pictures: which animals are about.</summary>
    internal sealed partial class AnimalsPart
    {
        internal IReadOnlyList<Beast> All => wilds?.Beasts;
    }
}
