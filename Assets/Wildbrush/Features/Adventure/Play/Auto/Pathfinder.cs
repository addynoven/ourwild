using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// A way on foot, found by trying: <paramref name="probe"/> walks from one point towards the next with the
    /// real walker and says where it came to, so walls, slopes, trunks and stairs all count. Done a bit at a
    /// time with <see cref="Work"/>. When the goal cannot be reached, the way leads as near to it as one gets.
    /// </summary>
    public sealed class Pathfinder
    {
        public delegate bool Probe(Vector3 from, Vector3 to, out Vector3 landed);

        public const float Cell = .4f;
        private const float Level = 1.2f, Keen = 1.3f;

        private struct Node
        {
            public Vector3 At;
            public int From;
            public float Gone;
            public bool Closed;
        }

        private readonly Probe probe;
        private readonly Vector3 start, goal;
        private readonly float near;
        private readonly int most;
        private readonly List<Node> nodes = new List<Node>();
        private readonly Dictionary<(int, int, int), int> at = new Dictionary<(int, int, int), int>();
        private readonly SortedSet<(float, int)> open = new SortedSet<(float, int)>();
        private int best, closed;
        private float bestFar;

        public Pathfinder(Vector3 start, Vector3 goal, float near, Probe probe, int most = 6000)
        {
            this.start = start;
            this.goal = goal;
            this.near = near;
            this.probe = probe;
            this.most = most;
            nodes.Add(new Node { At = start, From = -1 });
            at[Key(start)] = 0;
            bestFar = Far(start);
            open.Add((bestFar, 0));
        }

        public bool Done { get; private set; }
        /// <summary>The goal itself was reached.</summary>
        public bool Found { get; private set; }

        /// <summary>Flat metres to the goal, plus the height when it is another floor.</summary>
        private float Far(Vector3 from) => Flat(from, goal) + Mathf.Max(0f, Mathf.Abs(from.y - goal.y) - 1.5f) * 2f;

        public static float Flat(Vector3 a, Vector3 b) => (float)Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));

        private (int, int, int) Key(Vector3 p) =>
            ((int)Math.Round((p.x - start.x) / Cell), (int)Math.Round((p.z - start.z) / Cell), (int)Math.Round((p.y - start.y) / Level));

        /// <summary>Look at this many more cells. True when the search is over.</summary>
        public bool Work(int cells)
        {
            while (!Done && cells-- > 0)
            {
                if (open.Count == 0 || closed >= most)
                {
                    Done = true;
                    break;
                }
                (float, int) first = open.Min;
                open.Remove(first);
                int index = first.Item2;
                Node node = nodes[index];
                if (node.Closed) continue;
                node.Closed = true;
                nodes[index] = node;
                closed++;
                float far = Far(node.At);
                if (far < bestFar)
                {
                    bestFar = far;
                    best = index;
                }
                if (Flat(node.At, goal) <= near && Mathf.Abs(node.At.y - goal.y) < 1.5f)
                {
                    best = index;
                    Done = Found = true;
                    break;
                }
                (int ix, int iz, int _) = Key(node.At);
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        var to = new Vector3(start.x + (ix + dx) * Cell, node.At.y, start.z + (iz + dz) * Cell);
                        if (!probe(node.At, to, out Vector3 landed)) continue;
                        var key = Key(landed);
                        float gone = node.Gone + Vector3.Distance(node.At, landed);
                        if (at.TryGetValue(key, out int known))
                        {
                            Node other = nodes[known];
                            if (other.Closed || other.Gone <= gone) continue;
                            other.From = index;
                            other.Gone = gone;
                            other.At = landed;
                            nodes[known] = other;
                            open.Add((gone + Far(landed) * Keen, known));
                            continue;
                        }
                        at[key] = nodes.Count;
                        open.Add((gone + Far(landed) * Keen, nodes.Count));
                        nodes.Add(new Node { At = landed, From = index, Gone = gone });
                    }
            }
            return Done;
        }

        /// <summary>The points to walk through, without the start. Empty when nowhere is nearer than here.</summary>
        public List<Vector3> Way()
        {
            var way = new List<Vector3>();
            for (int i = best; i > 0; i = nodes[i].From) way.Add(nodes[i].At);
            way.Reverse();
            return way;
        }
    }
}
