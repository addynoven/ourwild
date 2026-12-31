using System;
using System.Text;

namespace Wildbrush.Adventure.Play
{
    /// <summary>What "Play together" shows.</summary>
    public enum TogetherView
    {
        /// <summary>In one's own adventure, no room open: a name, and open one.</summary>
        Start,
        /// <summary>Five letters and a name, to join.</summary>
        Form,
        Looking,
        NoLine,
        /// <summary>A guest: the valley is on its way.</summary>
        Coming,
        /// <summary>One's own room.</summary>
        Room,
        /// <summary>A guest in the friend's valley.</summary>
        Visiting,
    }

    public enum TogetherButton { Open, Join, Cancel, Copy, Close, Leave, Back }

    /// <summary>The states and sums of the page, without a picture.</summary>
    public static class TogetherPageRules
    {
        public const string Letters = "ABCDEFGHJKMNPQRSTUVWXYZ";
        public const int CodeLength = 5, NameLength = 16;
        public const string Home = "ws://127.0.0.1:8787/play";

        /// <param name="phase">Null: there is no room.</param>
        public static TogetherView View(TogetherPhase? phase, bool host, bool offline, bool inAdventure)
        {
            if (phase == null || phase == TogetherPhase.Over) return inAdventure && (phase == null || host) ? TogetherView.Start : TogetherView.Form;
            // The host's page keeps the letters in sight when the line is lost for a while.
            if (host) return phase == TogetherPhase.Playing ? TogetherView.Room : offline ? TogetherView.NoLine : TogetherView.Looking;
            if (phase == TogetherPhase.Playing) return TogetherView.Visiting;
            if (offline) return TogetherView.NoLine;
            return phase == TogetherPhase.Loading ? TogetherView.Coming : TogetherView.Looking;
        }

        /// <summary>The buttons of a view, the first the one Enter presses. Every view has a way back.</summary>
        public static TogetherButton[] Buttons(TogetherView view)
        {
            switch (view)
            {
                case TogetherView.Start: return new[] { TogetherButton.Open, TogetherButton.Back };
                case TogetherView.Form: return new[] { TogetherButton.Join, TogetherButton.Back };
                case TogetherView.Room: return new[] { TogetherButton.Copy, TogetherButton.Close, TogetherButton.Back };
                case TogetherView.Visiting: return new[] { TogetherButton.Copy, TogetherButton.Leave, TogetherButton.Back };
                default: return new[] { TogetherButton.Cancel };
            }
        }

        public static string Text(TogetherButton button)
        {
            switch (button)
            {
                case TogetherButton.Open: return "Open the room";
                case TogetherButton.Join: return "Join";
                case TogetherButton.Cancel: return "Cancel";
                case TogetherButton.Copy: return "Copy";
                case TogetherButton.Close: return "Close the room";
                case TogetherButton.Leave: return "Leave the room";
                default: return "Back";
            }
        }

        /// <summary>The line under the letters. <paramref name="share"/>: how much of the valley is here, 0 to 1.</summary>
        public static string Said(TogetherView view, bool offline, float share)
        {
            switch (view)
            {
                case TogetherView.Looking: return "Looking for the room...";
                case TogetherView.NoLine: return "No connection. Trying again...";
                case TogetherView.Coming: return "The valley is coming: " + (int)(Math.Max(0f, Math.Min(1f, share)) * 100f) + " %";
                case TogetherView.Room: return offline ? "No connection. Trying again..." : "Tell your friends these letters";
                case TogetherView.Visiting: return offline ? "No connection. Trying again..." : "You are visiting";
                default: return "";
            }
        }

        /// <summary>Why a room is over, in plain words. Empty when we left by ourselves.</summary>
        public static string Why(string why)
        {
            switch (why ?? "")
            {
                case "": return "";
                case "code": return "No room has these letters.";
                case "full": return "That room is full.";
                case "version": return "Your two games are not the same version.";
                case "name": return "That name will not do.";
                case "busy": return "The server is busy. Try again soon.";
                case "rate":
                case "size": return "The server closed the line: too much was sent.";
                case "host left": return "The host has left.";
                default: return "Playing together has ended.";
            }
        }

        /// <summary>What may stand as a code: the server's letters, large, five at most; all else falls away.</summary>
        public static string Code(string typed)
        {
            var code = new StringBuilder(CodeLength);
            foreach (char c in typed ?? "")
            {
                char large = char.ToUpperInvariant(c);
                if (code.Length < CodeLength && Letters.IndexOf(large) >= 0) code.Append(large);
            }
            return code.ToString();
        }

        /// <summary>A name while it is typed: no control signs, 16 at most.</summary>
        public static string Typed(string name)
        {
            var kept = new StringBuilder(NameLength);
            foreach (char c in name ?? "")
                if (kept.Length < NameLength && !char.IsControl(c))
                    kept.Append(c);
            // Never half of a sign that takes two.
            if (kept.Length > 0 && char.IsHighSurrogate(kept[kept.Length - 1])) kept.Length--;
            return kept.ToString();
        }

        /// <summary>The name as it is sent: trimmed. Empty: not yet a name.</summary>
        public static string Name(string name) => Typed((name ?? "").Trim()).Trim();

        public static bool Address(string address) =>
            Uri.TryCreate((address ?? "").Trim(), UriKind.Absolute, out Uri uri) && (uri.Scheme == "ws" || uri.Scheme == "wss") && uri.Host.Length > 0;

        /// <summary>The server asked for on the command line (<c>-server ws://...</c>), or null.</summary>
        public static string Argument(string[] args)
        {
            for (int i = 0; args != null && i + 1 < args.Length; i++)
                if (args[i] == "-server" && Address(args[i + 1]))
                    return args[i + 1].Trim();
            return null;
        }
    }
}
