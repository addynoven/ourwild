using System;
using System.Collections.Generic;
using Wildbrush.Scenery;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play
{
    public enum ValleyPhase
    {
        None,
        /// <summary>The adventure being played is on its way to becoming a valley.</summary>
        Sharing,
        /// <summary>Asking to be let in.</summary>
        Entering,
        /// <summary>The land and the state are coming; <see cref="Valley.Part"/> says how far.</summary>
        Loading,
        Playing,
        /// <summary>No line: one plays on, and what one does is sent when the line is back.</summary>
        Lost,
        /// <summary>Refused or ended; <see cref="Valley.Why"/>.</summary>
        Over,
    }

    /// <summary>A valley this computer has been in.</summary>
    public sealed class Known
    {
        public string Code, Title;
        /// <summary>Unix seconds.</summary>
        public long Played;
        public string[] Names;
    }

    /// <summary>What the server says about a valley. <see cref="Names"/> and <see cref="Here"/> go by slot.</summary>
    public sealed class Seen
    {
        public string Title;
        public string[] Names;
        public bool[] Here;
        public long Played;
    }

    /// <summary>The shared valley as the pages use it (docs/adventure-valley.md, section 4).</summary>
    public static class Valley
    {
        private static readonly Known[] none = new Known[0];

        /// <summary>The valleys on this computer, last played first.</summary>
        public static IReadOnlyList<Known> All => none;
        public static ValleyPhase Phase => ValleyPhase.None;
        /// <summary>Eight letters without a dash, or "".</summary>
        public static string Code => "";
        /// <summary>Why it is over: the server's word ("code", "full", "version" ...) or "".</summary>
        public static string Why => "";
        /// <summary>How much has come or gone while loading or sharing, 0 to 1.</summary>
        public static float Part => 0f;

        /// <summary>The adventure now being played becomes a valley.</summary>
        public static void Share(string name, string title) { }

        public static void Enter(StudioScreen studio, Kit kit, string code, string name) { }

        /// <summary>Saves, then goes.</summary>
        public static void Leave() { }

        /// <summary>Only from this computer's list.</summary>
        public static void Forget(string code) { }

        /// <summary>Title, names, who is in now; null when not reachable.</summary>
        public static void Ask(string code, Action<Seen> then) { }
    }
}
