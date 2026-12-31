using System;
using System.Text;

namespace Wildbrush.Adventure.Play
{
    /// <summary>What may stand as a name and as a server's address.</summary>
    public static class TogetherPageRules
    {
        public const string Letters = "ABCDEFGHJKMNPQRSTUVWXYZ";
        public const int NameLength = 16;
        /// <summary>The friends' server, online for all. Another one: <c>-server</c>, or the page.</summary>
        public const string Home = "wss://wildbrush-valley.wildbrush-share.workers.dev";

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
