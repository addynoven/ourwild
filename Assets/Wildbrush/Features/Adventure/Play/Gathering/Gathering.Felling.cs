using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    // Which living trees are down: all of it follows from the picks, so it is saved and shared with them.
    public sealed partial class Gathering
    {
        private readonly Dictionary<long, Vector2> stood = new Dictionary<long, Vector2>();
        private readonly Dictionary<int, long> ids = new Dictionary<int, long>();

        /// <summary>Tell the world which trees are down now.</summary>
        private void Refell()
        {
            if (growth == null) return;
            var down = new HashSet<long>();
            picks.Each((key, day, taken) =>
            {
                if (!Growth.IsTree(key)) return;
                int used = picks.Used(key, Play.State.Day);
                if (!DeadTree.Felled(used) && !DeadTree.IsGone(used)) return;
                if (!ids.TryGetValue(key, out long id))
                {
                    if (!growth.TreeOf(key, out Plant tree)) return;
                    ids[key] = id = tree.Id;
                    stood[id] = new Vector2(tree.X, tree.Z);
                }
                down.Add(id);
            });
            Fell(down);
        }

        /// <summary>Only where something changed is the land laid out anew.</summary>
        private void Fell(HashSet<long> down)
        {
            WorldData world = Play.World;
            if (world.Felled.SetEquals(down)) return;
            Area changed = default;
            foreach (long id in down)
                if (!world.Felled.Contains(id))
                    Add(ref changed, id);
            foreach (long id in world.Felled)
                if (!down.Contains(id))
                    Add(ref changed, id);
            world.Felled.Clear();
            world.Felled.UnionWith(down);
            world.FelledArea = changed;
            world.FelledTurn++;
            if (!changed.Empty) Play.Land?.Touch(changed);
        }

        private void Add(ref Area area, long id)
        {
            if (stood.TryGetValue(id, out Vector2 at)) area.Add(Area.Around(at.x, at.y, 2f));
        }
    }
}
