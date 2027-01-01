using System;
using System.Collections.Generic;
using System.Text;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    public enum ShareEnd
    {
        /// <summary>The land was sent just now: the adventure being played is the valley.</summary>
        Shared,
        /// <summary>The adventure already has its valley: one goes into it, with what was done there.</summary>
        GoBack,
        Failed,
    }

    /// <summary>
    /// One adventure keeps one code. What is remembered for an adventure: nothing, "CODE?" (the server gave the code,
    /// the land has not arrived) or "CODE" (the valley is ready). A new code is asked for only while nothing is
    /// remembered, or when the server says it does not know the old one; never because it was not reached.
    /// </summary>
    public sealed class ValleyShare
    {
        public const string NotReached = "The server was not reached.", NotSent = "The land could not be sent.";

        /// <summary>A request: method, path, body, and what to do with the answer.</summary>
        public Action<string, string, byte[], Action<StoreAnswer>> Ask;
        public Func<string> Recall;
        public Action<string> Remember;
        /// <summary>The land's bytes; null when it cannot be written.</summary>
        public Func<byte[]> Land;
        /// <summary>False once the player went elsewhere: what the server gave is remembered, nothing else is done.</summary>
        public Func<bool> Wanted;
        /// <summary>The end, the code (or why it failed), and the land if it was just sent.</summary>
        public Action<ShareEnd, string, byte[]> Done;

        private string query;
        private bool renewed;

        public void Run(string name, string title)
        {
            query = "?name=" + Uri.EscapeDataString(name) + "&title=" + Uri.EscapeDataString(title);
            string kept = Recall() ?? "";
            if (kept.Length == 0) Make();
            else if (kept.EndsWith("?", StringComparison.Ordinal)) Send(kept.Substring(0, kept.Length - 1));
            else
                Ask("GET", "/valley/" + kept, null, answer =>
                {
                    if (!Wanted()) return;
                    if (answer.Status == 200) Done(ShareEnd.GoBack, kept, null);
                    else if (answer.Status == 404) Renew();
                    else Done(ShareEnd.Failed, NotReached, null);
                });
        }

        private void Renew()
        {
            Remember("");
            if (renewed) Done(ShareEnd.Failed, NotReached, null);
            else
            {
                renewed = true;
                Make();
            }
        }

        private void Make() => Ask("POST", "/valley" + query, null, made =>
        {
            string code = made.Status >= 200 && made.Status < 300 && WireText.Read(Encoding.UTF8.GetString(made.Body ?? new byte[0])) is Dictionary<string, object> said
                ? WireText.Text(said, "code") : null;
            if (code != null) Remember(code + "?");
            if (!Wanted()) return;
            if (code == null) Done(ShareEnd.Failed, NotReached, null);
            else Send(code);
        });

        private void Send(string code)
        {
            byte[] land = Land();
            if (land == null)
            {
                Done(ShareEnd.Failed, "The land could not be written.", null);
                return;
            }
            Ask("PUT", "/valley/" + code + "/land", land, put =>
            {
                bool sent = put.Status >= 200 && put.Status < 300;
                // 409: it has its land already (the answer was lost the last time). It is not written over.
                if (sent || put.Status == 409) Remember(code);
                if (!Wanted()) return;
                if (sent) Done(ShareEnd.Shared, code, land);
                else if (put.Status == 409) Done(ShareEnd.GoBack, code, null);
                else if (put.Status == 404) Renew();
                else Done(ShareEnd.Failed, put.Status == 413 ? "size" : NotSent, null);
            });
        }
    }
}
