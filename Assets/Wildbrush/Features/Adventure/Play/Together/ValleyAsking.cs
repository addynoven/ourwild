using System;
using System.Collections.Generic;
using System.Text;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// How the server is asked after the valleys of the list: a few at a time, each once, and what an answer says
    /// about a valley that is no more. No Unity.
    /// </summary>
    public sealed class ValleyAsking
    {
        public const int AtOnce = 3;
        private readonly Queue<string> next = new Queue<string>();
        private readonly Dictionary<string, List<Action>> wanted = new Dictionary<string, List<Action>>();
        private readonly Dictionary<string, Action<Action>> starts = new Dictionary<string, Action<Action>>();
        private int open;

        /// <summary>
        /// <paramref name="start"/> sends the request and calls what it is given once the answer is in. Asked again
        /// while it waits or is on its way, nothing more is sent: only <paramref name="after"/> is kept.
        /// </summary>
        public void Add(string code, Action<Action> start, Action after)
        {
            if (wanted.TryGetValue(code, out List<Action> same))
            {
                same.Add(after);
                return;
            }
            wanted[code] = new List<Action> { after };
            starts[code] = start;
            next.Enqueue(code);
            Go();
        }

        private void Go()
        {
            while (open < AtOnce && next.Count > 0)
            {
                string code = next.Dequeue();
                Action<Action> start = starts[code];
                starts.Remove(code);
                open++;
                start(() =>
                {
                    open--;
                    List<Action> all = wanted[code];
                    wanted.Remove(code);
                    foreach (Action one in all) one?.Invoke();
                    Go();
                });
            }
        }

        /// <summary>
        /// Only the server's own clear word that there is no such valley (server/src/index.ts). Not a fault of the
        /// net, not "too many", not another program's 404.
        /// </summary>
        public static bool Gone(int status, byte[] body) =>
            status == 404 && body != null && Encoding.UTF8.GetString(body).Contains("\"unknown\"");
    }
}
