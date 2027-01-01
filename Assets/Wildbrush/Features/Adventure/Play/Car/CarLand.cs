using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>The height map, the trees, the big rocks and the houses as the car meets them.</summary>
    internal sealed class CarLand : ICarLand
    {
        private const float Roof = 6f;
        private readonly AdventurePlay play;
        private readonly List<Vector3> houses = new List<Vector3>();
        private readonly List<Plant> trees = new List<Plant>();
        private Vector2Int cell = new Vector2Int(int.MinValue, 0);
        private int turn;

        public CarLand(AdventurePlay play)
        {
            this.play = play;
            foreach (MapPlace place in play.World.Spots)
            {
                float round = place.Type == PlaceType.Cabin ? 6f : place.Type == PlaceType.RadioTower || place.Type == PlaceType.Lighthouse ? 5f
                    : place.Type == PlaceType.Ruin || place.Type == PlaceType.Cave ? Mathf.Min(place.Radius * .7f, 7f)
                    : place.Type == PlaceType.Camp ? 4f : place.Type == PlaceType.FoxDen ? 2.5f : 0f;
                if (round > 0f) houses.Add(new Vector3(place.X, round, place.Z));
            }
            // Every cabin that stands, the far one too, which is no place on the map's list of its own.
            foreach (Cabin cabin in play.World.Cabins) houses.Add(new Vector3(cabin.X, 5.5f, cabin.Z));
        }

        public float Height(float x, float z) => play.World.Height(x, z);
        public float Depth(float x, float z) => WorldData.WaterLevel - play.World.Height(x, z);

        public bool Solid(float x, float z, float radius)
        {
            if (new Vector2(x, z).magnitude > play.World.WalkRadius - radius) return true;
            if (House(x, z, radius)) return true;
            Gather(x, z);
            var open = play.Walker?.Open;
            foreach (Plant tree in trees)
            {
                float keep = radius + tree.Height * .012f;
                if ((x - tree.X) * (x - tree.X) + (z - tree.Z) * (z - tree.Z) < keep * keep && (open == null || !open(tree.X, tree.Z))) return true;
            }
            if (play.Walker?.Boulders == null) return false;
            var at = new Vector3(x, play.World.Height(x, z), z);
            Vector3 pushed = play.Walker.Boulders(at, radius);
            return (pushed.x - x) * (pushed.x - x) + (pushed.z - z) * (pushed.z - z) > .0025f;
        }

        private bool House(float x, float z, float radius)
        {
            foreach (Vector3 house in houses)
                if ((x - house.x) * (x - house.x) + (z - house.z) * (z - house.z) < (house.y + radius) * (house.y + radius))
                    return true;
            return false;
        }

        /// <summary>A house in the air here too: no higher than its roof.</summary>
        public bool House(float x, float y, float z, float radius) => y < Height(x, z) + Roof && House(x, z, radius);

        public int Trees(float x, float z, float within)
        {
            Gather(x, z);
            int count = 0;
            foreach (Plant tree in trees)
                if ((x - tree.X) * (x - tree.X) + (z - tree.Z) * (z - tree.Z) < within * within)
                    count++;
            return count;
        }

        private void Gather(float x, float z)
        {
            var now = new Vector2Int(Mathf.FloorToInt(x / 16f), Mathf.FloorToInt(z / 16f));
            if (now == cell && turn == play.World.FelledTurn) return;
            cell = now;
            turn = play.World.FelledTurn;
            trees.Clear();
            // Its own cell and the ring round it.
            Scatter.Trees(play.World, (now.x - 1) * 16f, (now.y - 1) * 16f, 48f, trees);
        }
    }
}
