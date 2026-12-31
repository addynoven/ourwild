using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Land
{
    /// <summary>
    /// A huge world is drawn as a big one is, with two things more: chunks are laid ahead of the walker a little
    /// each frame, and the far tiles stand only as far as the haze lets one see, built from the plan.
    /// </summary>
    public sealed partial class WorldView
    {
        /// <summary>Laying ground a frame, in milliseconds.</summary>
        private const double LayBudget = 2.0;
        /// <summary>Far tiles are made within this far and let go beyond the second.</summary>
        private const float FarTiles = 896f, FarTilesKept = 1024f;

        /// <summary>The world as the far land reads it: itself, unless it is huge.</summary>
        private WorldData distant;
        private Vector2Int standsAt = new Vector2Int(int.MinValue, 0);

        private Tile NewTile(int i)
        {
            var tile = new Tile { Root = new GameObject("Far " + i), Ground = new Mesh(), Trees = new Mesh() };
            tile.Root.transform.SetParent(root, false);
            Kit.Show(tile.Root.transform, "Ground", tile.Ground, kit.Ground);
            tile.Flat = Kit.Show(tile.Root.transform, "Trees", tile.Trees, kit.Tree);
            return tile;
        }

        /// <summary>How far a block's middle is from a place.</summary>
        private float BlockFar(int block, Vector3 from) => Vector2.Distance(new Vector2(from.x, from.z),
            new Vector2(streaming.BlockX(block) + Streaming.Block / 2f, streaming.BlockZ(block) + Streaming.Block / 2f));

        /// <summary>Which far tiles there are to be. Looked at again when the walker is in another block.</summary>
        private void FarStands(Vector3 focus)
        {
            var at = new Vector2Int(Mathf.FloorToInt(focus.x / Streaming.Block), Mathf.FloorToInt(focus.z / Streaming.Block));
            if (at == standsAt) return;
            standsAt = at;
            for (int i = 0; i < tiles.Length; i++)
            {
                float far = BlockFar(i, focus);
                if (tiles[i] == null)
                {
                    if (far >= FarTiles) continue;
                    tiles[i] = NewTile(i);
                    tiles[i].GroundStale = tiles[i].TreesStale = true;
                }
                else if (far > FarTilesKept && !streaming.IsOpen(i))
                {
                    Object.Destroy(tiles[i].Ground);
                    Object.Destroy(tiles[i].Trees);
                    Object.Destroy(tiles[i].Root);
                    tiles[i] = null;
                }
            }
            world.Chunks.Trim(focus.x + world.Half, focus.z + world.Half);
        }

        /// <summary>Lay ahead: round the walker and round where they will be in a few seconds.</summary>
        private void LayAhead(Vector3 focus, bool all)
        {
            float x = focus.x + world.Half, z = focus.z + world.Half;
            Vector2 on = Vector2.ClampMagnitude(speed * Streaming.AheadSeconds, Streaming.MostAhead);
            long from = LandCost.Start();
            world.Chunks.Ready(x, z, x + on.x, z + on.y, all ? double.MaxValue : LayBudget, elapsed);
            LandCost.Stop("land: chunks", from);
        }

        /// <summary>The next far tile to build: of a huge world the nearest, else the first.</summary>
        private int StaleTile()
        {
            int best = -1;
            float near = float.MaxValue;
            for (int b = 0; b < tiles.Length; b++)
            {
                Tile tile = tiles[b];
                if (tile == null || !tile.Root.activeSelf || !(tile.GroundStale || tile.TreesStale)) continue;
                if (!world.Huge) return b;
                float far = BlockFar(b, lastFocus);
                if (far >= near) continue;
                near = far;
                best = b;
            }
            return best;
        }
    }
}
