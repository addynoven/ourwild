using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Land
{
    /// <summary>
    /// A big world, loaded in pieces: patches near the walker or the camera, the rest of the land as coarse
    /// tiles of 128 m with flat trees. <see cref="Streaming"/> says which is which.
    /// </summary>
    public sealed partial class WorldView
    {
        /// <summary>Building time a frame, in milliseconds. The browser has one thread.</summary>
        private const double FrameBudget = 2.0;
        private const float CoarseStep = 8f, MiddleStep = 4f, Skirt = 4f;
        /// <summary>Every so many of the trees stand in a coarse tile, each that much larger.</summary>
        private const int FlatKept = 4;
        /// <summary>The shade and leaf pictures of a big world, in metres, and how they follow.</summary>
        private const int Window = 512, Follow = 16, Margin = 4;

        private sealed class Tile
        {
            public GameObject Root, Flat;
            public Mesh Ground, Trees;
            public bool TreesStale = true, GroundStale;
        }

        private Streaming streaming;
        private Tile[] tiles = new Tile[0];
        private readonly Stack<Patch> pool = new Stack<Patch>();
        private readonly List<int> opened = new List<int>(), closed = new List<int>();
        private readonly List<int> liveLawns = new List<int>(), goneLawns = new List<int>();
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private Vector3 lastFocus;
        private Vector2 speed;
        private System.Func<bool> step;

        private void LoadBig()
        {
            streaming = new Streaming(world.Size);
            tiles = new Tile[streaming.Blocks * streaming.Blocks];
            for (int i = 0; i < tiles.Length; i++)
            {
                Tile tile = tiles[i] = new Tile { Root = new GameObject("Far " + i), Ground = new Mesh(), Trees = new Mesh() };
                tile.Root.transform.SetParent(root, false);
                Kit.Show(tile.Root.transform, "Ground", tile.Ground, kit.Ground);
                tile.Flat = Kit.Show(tile.Root.transform, "Trees", tile.Trees, kit.Tree);
                TileGround(i);
            }
            lastFocus = Vector3.zero;
            speed = Vector2.zero;
        }

        /// <summary>Everything of the world shown before goes, before another is loaded.</summary>
        private void Drop()
        {
            foreach (Tile tile in tiles)
            {
                Object.Destroy(tile.Ground);
                Object.Destroy(tile.Trees);
                Object.Destroy(tile.Root);
            }
            tiles = new Tile[0];
            foreach (Patch patch in patches)
                if (patch != null)
                    Destroy(patch);
            while (pool.Count > 0) Destroy(pool.Pop());
            foreach (Lawn lawn in lawns)
                if (lawn?.Root != null)
                {
                    Object.Destroy(lawn.Mesh);
                    Object.Destroy(lawn.Root);
                }
            patches = new Patch[0];
            lawns = new Lawn[0];
            birches.Clear();
            dirty.Clear();
            craggy.Clear();
            liveLawns.Clear();
            streaming = null;
        }

        private static void Destroy(Patch patch)
        {
            if (patch.Root == null) return;
            foreach (MeshFilter filter in patch.Root.GetComponentsInChildren<MeshFilter>(true)) Object.Destroy(filter.sharedMesh);
            Object.Destroy(patch.Root);
        }

        private void TileGround(int block)
        {
            Tile tile = tiles[block];
            Meshes.Terrain(tile.Ground, world, streaming.BlockX(block), streaming.BlockZ(block), Streaming.Block, Streaming.Block, CoarseStep, Skirt);
            tile.GroundStale = false;
        }

        private void TileTrees(int block)
        {
            plants.Clear();
            Scatter.Trees(world, streaming.BlockX(block), streaming.BlockZ(block), Streaming.Block, plants);
            int kept = 0;
            for (int i = 0; i < plants.Count; i += FlatKept)
            {
                Plant p = plants[i];
                p.Width *= 1.8f;
                p.Height *= 1.15f;
                plants[kept++] = p;
            }
            plants.RemoveRange(kept, plants.Count - kept);
            cards.Clear();
            foreach (Plant p in plants) cards.Tree(p, AlreadyThere);
            cards.Apply(tiles[block].Trees);
            tiles[block].TreesStale = false;
        }

        private void TouchBig(Area area, float spill)
        {
            Mark(area, spill, Streaming.Block, streaming.Blocks, b => tiles[b].TreesStale = tiles[b].GroundStale = true);
            Mark(area, spill, Chunk, Chunks, i =>
            {
                if (patches[i] != null) patches[i].Stale = true;
            });
            Mark(area, RockReach, Chunk, Chunks, i =>
            {
                if (patches[i] != null) craggy.Add(i);
            });
        }

        private void Release(int index)
        {
            Patch patch = patches[index];
            if (patch == null) return;
            patches[index] = null;
            craggy.Remove(index);
            birches.Remove(index);
            if (patch.Root != null)
            {
                patch.Root.SetActive(false);
                foreach (MeshFilter filter in patch.Root.GetComponentsInChildren<MeshFilter>(true)) filter.sharedMesh.Clear();
            }
            patch.Births.Clear();
            patch.Before.Clear();
            patch.Built = false;
            patch.Stage = 0;
            pool.Push(patch);
        }

        private void TickBig(Vector3 focus, bool all)
        {
            float dt = Time.deltaTime;
            Vector3 moved = focus - lastFocus;
            lastFocus = focus;
            // A jump (a new place to stand) is no speed to load ahead by.
            Vector2 now = dt > 0f && moved.magnitude < 20f ? new Vector2(moved.x, moved.z) / dt : Vector2.zero;
            speed = Vector2.Lerp(speed, now, .2f);
            streaming.Look(focus.x, focus.z, speed.x, speed.y, opened, closed);
            foreach (int block in closed)
            {
                for (int n = 0; n < Streaming.PatchesInBlock; n++) Release(streaming.PatchOf(block, n));
                tiles[block].Root.SetActive(true);
            }
            foreach (int block in opened)
                for (int n = 0; n < Streaming.PatchesInBlock; n++)
                {
                    int i = streaming.PatchOf(block, n);
                    patches[i] = pool.Count > 0 ? pool.Pop() : new Patch();
                    patches[i].Stale = true;
                }
            step ??= Step;
            Streaming.Spend(all ? double.MaxValue : FrameBudget, () => clock.Elapsed.TotalMilliseconds, step);
            // A coarse tile goes only once all that replaces it stands.
            foreach (int block in streaming.Open)
            {
                if (!tiles[block].Root.activeSelf) continue;
                bool whole = true;
                for (int n = 0; n < Streaming.PatchesInBlock && whole; n++) whole = patches[streaming.PatchOf(block, n)].Built;
                if (!whole) continue;
                for (int n = 0; n < Streaming.PatchesInBlock; n++) patches[streaming.PatchOf(block, n)].Root.SetActive(true);
                tiles[block].Root.SetActive(false);
            }
            FollowWindow(focus, all);
        }

        /// <summary>One piece of building, the most wanted; false when all stands.</summary>
        private bool Step()
        {
            int best = -1;
            float near = float.MaxValue;
            foreach (int block in streaming.Open)
                for (int n = 0; n < Streaming.PatchesInBlock; n++)
                {
                    int i = streaming.PatchOf(block, n);
                    Patch patch = patches[i];
                    if (!patch.Stale && patch.Stage == 0 && patch.Full == streaming.Full(i, patch.Full)) continue;
                    float d = streaming.Distance(i);
                    if (d >= near) continue;
                    near = d;
                    best = i;
                }
            if (best >= 0)
            {
                BuildPiece(best);
                return true;
            }
            for (int b = 0; b < tiles.Length; b++)
            {
                if (!tiles[b].Root.activeSelf || !(tiles[b].GroundStale || tiles[b].TreesStale)) continue;
                if (tiles[b].GroundStale) TileGround(b);
                else TileTrees(b);
                return true;
            }
            return false;
        }

        /// <summary>A patch in three pieces (ground, trees, the rest), so that one frame does not carry it all.</summary>
        private void BuildPiece(int index)
        {
            Patch patch = patches[index];
            if (patch.Root == null)
            {
                Stage(patch, index);
                patch.Root.SetActive(false);
            }
            if (patch.Stale || patch.Stage == 0)
            {
                patch.Stale = false;
                patch.Stage = 0;
                patch.Full = streaming.Full(index, patch.Full);
            }
            float x0 = streaming.PatchX(index), z0 = streaming.PatchZ(index);
            switch (patch.Stage)
            {
                case 0:
                    Meshes.Terrain(patch.Ground, world, x0, z0, Chunk, Chunk, patch.Full ? 1f : MiddleStep, patch.Full ? 0f : Skirt);
                    patch.Stage = 1;
                    break;
                case 1:
                    BuildTrees(patch, index, x0, z0, patch.Full);
                    patch.Stage = 2;
                    break;
                default:
                    if (patch.Full) BuildPlants(patch, x0, z0);
                    else
                    {
                        patch.Tops.Clear();
                        patch.Shade.Clear();
                        patch.Plants.Clear();
                        patch.Rocks.Clear();
                    }
                    patch.Stage = 0;
                    patch.Built = true;
                    craggy.Add(index);
                    break;
            }
        }

        private void GrassBig(Vector3 focus, List<int> near)
        {
            var at = new Vector2(focus.x, focus.z);
            int x = Mathf.FloorToInt((focus.x + world.Half) / GrassChunk), z = Mathf.FloorToInt((focus.z + world.Half) / GrassChunk);
            int reach = Mathf.CeilToInt(GrassFar / GrassChunk) + 1;
            near.Clear();
            for (int j = Mathf.Max(0, z - reach); j <= Mathf.Min(GrassChunks - 1, z + reach); j++)
            for (int i = Mathf.Max(0, x - reach); i <= Mathf.Min(GrassChunks - 1, x + reach); i++)
            {
                int n = j * GrassChunks + i;
                if ((Middle(n, GrassChunk, GrassChunks) - at).magnitude >= GrassFar) continue;
                if (lawns[n] == null)
                {
                    lawns[n] = new Lawn();
                    liveLawns.Add(n);
                }
                near.Add(n);
            }
            // Lawns left well behind are let go, meshes and all.
            for (int k = liveLawns.Count - 1; k >= 0; k--)
            {
                int n = liveLawns[k];
                float d = (Middle(n, GrassChunk, GrassChunks) - at).magnitude;
                if (d >= GrassFar && lawns[n].Root != null) lawns[n].Root.SetActive(false);
                if (d < GrassFar + 32f) continue;
                if (lawns[n].Root != null)
                {
                    Object.Destroy(lawns[n].Mesh);
                    Object.Destroy(lawns[n].Root);
                }
                lawns[n] = null;
                liveLawns.RemoveAt(k);
            }
        }

        /// <summary>The shade picture moves with the walker a strip at a time; what it keeps is slid along.</summary>
        private void FollowWindow(Vector3 focus, bool all)
        {
            int Wanted(float v) => Mathf.Clamp(Mathf.RoundToInt((v + world.Half - Window / 2f) / Follow) * Follow, 0, world.Size - Window);
            int x = Wanted(focus.x), z = Wanted(focus.z);
            if (x == windowX && z == windowZ) return;
            bool far = Mathf.Abs(x - windowX) >= Window / 2 || Mathf.Abs(z - windowZ) >= Window / 2;
            if (far || all)
            {
                Aim(x, z);
                Shade(WindowArea(0, 0, Window, Window));
                leavesStale = true;
                return;
            }
            // One strip a frame: sideways first, then forwards.
            int dx = Mathf.Clamp(x - windowX, -Follow, Follow), dz = dx != 0 ? 0 : Mathf.Clamp(z - windowZ, -Follow, Follow);
            if (dx != 0)
                for (int row = 0; row < Window; row++)
                    System.Array.Copy(shadePixels, row * Window + Mathf.Max(dx, 0), shadePixels, row * Window + Mathf.Max(-dx, 0), Window - Mathf.Abs(dx));
            else
                System.Array.Copy(shadePixels, Mathf.Max(dz, 0) * Window, shadePixels, Mathf.Max(-dz, 0) * Window, (Window - Mathf.Abs(dz)) * Window);
            Aim(windowX + dx, windowZ + dz);
            // Shade looks 5 m beyond an area, so ask for that much less.
            const int look = 5;
            Area strip = dx > 0 ? WindowArea(Window - dx + look, look, Window - look, Window - look)
                : dx < 0 ? WindowArea(look, look, -dx - look, Window - look)
                : dz > 0 ? WindowArea(look, Window - dz + look, Window - look, Window - look)
                : WindowArea(look, look, Window - look, -dz - look);
            Shade(strip);
            leavesStale = true;
        }

        /// <summary>Cells of the window, as metres of the world.</summary>
        private Area WindowArea(int x0, int z0, int x1, int z1) => new Area
        {
            MinX = windowX + x0 - world.Half, MinZ = windowZ + z0 - world.Half,
            MaxX = windowX + x1 - world.Half, MaxZ = windowZ + z1 - world.Half
        };

        private void Aim(int x, int z)
        {
            windowX = x;
            windowZ = z;
            var rect = new Vector4(x - world.Half, z - world.Half, 1f / windowSize, world.Big ? 1f : 0f);
            Shader.SetGlobalVector("_WindowRect", rect);
        }
    }
}
