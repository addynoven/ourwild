using System;
using System.Collections.Generic;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    /// <summary>
    /// What the map page asks of the world maker (Features/World/Making): the one thing that joins the two.
    /// While <see cref="MapPage.Maker"/> is null the page has no "New world".
    /// </summary>
    public interface IMapMaker
    {
        /// <summary>The kinds of world to choose among: a key for <see cref="OfKind"/> and the word on its card.</summary>
        IReadOnlyList<(string key, string words)> Kinds { get; }
        /// <summary>A code for this kind, with a new seed.</summary>
        string OfKind(string key);
        /// <summary>A code from a typed code or a sentence; <paramref name="understood"/> says what was made of it.</summary>
        string FromWords(string words, out string understood);
        string Surprise();
        /// <summary>
        /// Build the code's world a piece at a time, each value the share done; on the last piece
        /// <paramref name="done"/> gets the world and where one starts in it.
        /// </summary>
        IEnumerable<float> Steps(string code, Action<WorldData, float, float> done);
    }
}
