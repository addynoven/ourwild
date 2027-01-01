using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Land
{
    /// <summary>
    /// On foot the woods are models (<see cref="ForestView"/>); from above, and beyond the models' reach,
    /// they stay the painted cards. A card goes only where every model that replaces it already stands at
    /// its full size, so there is never a gap and never a ring where one begins.
    /// </summary>
    public sealed partial class WorldView
    {
        private const float WoodsTile = 96f;
        private readonly ForestView forest = new ForestView();
        /// <summary>The far woods' cards, square by square of 96 m, with the corner each begins at.</summary>
        private readonly List<(GameObject shown, float x, float z)> woodCards = new List<(GameObject, float, float)>();
        /// <summary>On foot at all, and on foot with the woods as models (not on a phone).</summary>
        private bool walking, afoot;
        private float cardsAt;

        /// <summary>Models standing on foot, those drawn last frame and the draw calls they took.</summary>
        public int ForestCount => forest.Count;
        public int ForestDrawn => forest.Drawn;
        public int ForestCalls => forest.Calls;
        public int LawnCells => forest.LawnCells;
        public int LawnTriangles => forest.LawnTriangles;

        private void Forest(Vector3 focus, Camera camera, bool onGround, bool all)
        {
            bool stepped = onGround != walking;
            walking = onGround;
            // A phone keeps the painted cards on foot as well: the models are millions of triangles.
            onGround &= !PhoneLook.On;
            bool turned = onGround != afoot || stepped;
            afoot = onGround;
            // Plant.shader and Model.shader: the grass leans away from these feet, and on foot the carpet of
            // cards is whole to 20 m and thins out, card by card, into the painted ground by 50 m.
            Shader.SetGlobalVector("_Walker", new Vector4(focus.x, focus.y, focus.z, walking && !GrassTrail.On ? 1f : 0f));
            // The living grass's own trail takes the place of the lean (GrassMotion.hlsl).
            GrassTrail.Ground = world.Height;
            if (walking) GrassTrail.Follow(0, focus, .45f, .85f);
            ForestRules.CarpetEdge(GrassFar, out float whole, out float gone, out float spread);
            Shader.SetGlobalVector("_GrassEdge", walking ? new Vector4(whole, gone, spread, 0f) : Vector4.zero);
            if (afoot) forest.Tick(focus, camera, all);
            if (!turned && !all && Time.time < cardsAt) return;
            cardsAt = Time.time + .25f;
            if (stepped) StaleLawns();
            long from = LandCost.Start();
            Cards(focus);
            LandCost.Stop("land: cards", from);
        }

        private void Cards(Vector3 focus)
        {
            float trees = ForestRules.TreeFar * (1f - ForestRules.TreeFade), small = ForestRules.MidFar * (1f - ForestRules.MidFade);
            for (int i = 0; i < patches.Length; i++)
            {
                Patch patch = patches[i];
                if (patch == null || patch.Root == null) continue;
                float x0 = i % Chunks * Chunk - world.Half, z0 = i / Chunks * Chunk - world.Half;
                bool treed = afoot && Within(focus, x0, z0, Chunk, trees) && forest.TreesStand(x0, z0, Chunk);
                bool grown = afoot && Within(focus, x0, z0, Chunk, small) && forest.FloorStands(x0, z0, Chunk);
                Show(patch.TreeCards, !treed);
                Show(patch.TopCards, !treed && !walking);
                Show(patch.PlantCards, !grown);
                Show(patch.RockCards, !grown);
            }
            for (int b = 0; b < tiles.Length; b++)
            {
                if (tiles[b] == null) continue; // a huge world makes its far tiles as one comes near them
                float x0 = streaming.BlockX(b), z0 = streaming.BlockZ(b);
                Show(tiles[b].Flat, !(afoot && Within(focus, x0, z0, Streaming.Block, trees) && forest.TreesStand(x0, z0, Streaming.Block)));
            }
            for (int i = 0; i < woodCards.Count; i++)
            {
                (GameObject shown, float x0, float z0) = woodCards[i];
                Show(shown, !(afoot && Within(focus, x0, z0, WoodsTile, trees) && forest.TreesStand(x0, z0, WoodsTile)));
            }
        }

        /// <summary>Does the whole square lie within this far of the walker?</summary>
        private static bool Within(Vector3 focus, float x0, float z0, float size, float far)
        {
            float dx = Mathf.Max(Mathf.Abs(focus.x - x0), Mathf.Abs(focus.x - x0 - size));
            float dz = Mathf.Max(Mathf.Abs(focus.z - z0), Mathf.Abs(focus.z - z0 - size));
            return dx * dx + dz * dz < far * far;
        }

        private static void Show(GameObject shown, bool on)
        {
            if (shown != null && shown.activeSelf != on) shown.SetActive(on);
        }

        /// <summary>
        /// The painted lawns are the carpet on foot as well, but there the way and the cabin's boards are
        /// kept free (<see cref="ForestView.Carpet"/>): they are made again when the walker comes or goes.
        /// </summary>
        private void StaleLawns()
        {
            if (world.Big)
            {
                for (int k = 0; k < liveLawns.Count; k++)
                    if (lawns[liveLawns[k]] != null)
                        lawns[liveLawns[k]].Stale = true;
                return;
            }
            for (int i = 0; i < lawns.Length; i++)
                if (lawns[i] != null)
                    lawns[i].Stale = true;
        }
    }
}
