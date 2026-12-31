using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The adventure's pages by name. Each adds itself from its own file:
    /// <code>[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    /// private static void Join() => Pages.Add("bag", Key.I, (play, about) => new BagPage(play));</code>
    /// Anyone opens one with <see cref="AdventurePlay.Open"/>. The same key or Esc closes it.
    /// </summary>
    public static class Pages
    {
        public delegate IStudioPage Maker(AdventurePlay play, object about);

        internal static readonly SortedDictionary<string, (Key key, Maker make, bool turns)> All =
            new SortedDictionary<string, (Key, Maker, bool)>(StringComparer.Ordinal);

        /// <param name="key">Opens it at any time on foot; Key.None: only from the game itself.</param>
        /// <param name="turns">The page minds its key itself: it closes on it, or turns to that leaf when another is open.</param>
        public static void Add(string name, Key key, Maker make, bool turns = false) => All[name] = (key, make, turns);
    }
}
