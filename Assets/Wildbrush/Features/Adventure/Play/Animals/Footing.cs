using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play.Wild
{
    /// <summary>Where an animal can put its feet: trunks, stones, water, walls, slopes and the cabin. No scene access.</summary>
    internal sealed class Footing
    {
        private const float Cell = 16f, DeckHeight = .56f;

        private struct Round
        {
            public float X, Z, R;
        }

        private readonly WorldData world;
        private readonly Dictionary<Vector2Int, Round[]> cells = new Dictionary<Vector2Int, Round[]>();
        private readonly List<Round> places = new List<Round>(), found = new List<Round>();
        private readonly List<Plant> trees = new List<Plant>();
        private readonly List<Rock> rocks = new List<Rock>();
        private readonly Boulders stones;
        private readonly List<Boulder> boulders = new List<Boulder>();
        private readonly float homeX, homeZ, homeSin, homeCos, homeY;

        /// <summary>Is there a cabin, and where.</summary>
        public readonly bool HasHome;
        public Vector2 Home => new Vector2(homeX, homeZ);
        public float HomeRadius { get; }

        public Footing(WorldData world)
        {
            this.world = world;
            stones = new Boulders(world);
            foreach (MapPlace place in world.Spots)
                switch (place.Type)
                {
                    case PlaceType.Cabin:
                        if (HasHome) break;
                        HasHome = true;
                        homeX = place.X;
                        homeZ = place.Z;
                        homeY = world.Height(place.X, place.Z);
                        homeSin = Mathf.Sin(place.Yaw * Mathf.Deg2Rad);
                        homeCos = Mathf.Cos(place.Yaw * Mathf.Deg2Rad);
                        HomeRadius = Mathf.Max(11f, place.Radius);
                        break;
                    case PlaceType.Cave:
                    case PlaceType.Ruin:
                    case PlaceType.RadioTower:
                    case PlaceType.Lighthouse:
                    case PlaceType.Camp:
                    case PlaceType.Quarry:
                        places.Add(new Round { X = place.X, Z = place.Z, R = place.Radius * .8f });
                        break;
                    case PlaceType.BearDen:
                    case PlaceType.FoxDen:
                        places.Add(new Round { X = place.X, Z = place.Z, R = 1.5f });
                        break;
                }
        }

        /// <summary>From the metres of the cabin's plan to the world.</summary>
        public Vector3 OfHome(float x, float y, float z) =>
            new Vector3(homeX + x * homeCos + z * homeSin, homeY + y, homeZ + z * homeCos - x * homeSin);

        private void InHome(float x, float z, out float lx, out float lz)
        {
            float dx = x - homeX, dz = z - homeZ;
            lx = dx * homeCos - dz * homeSin;
            lz = dx * homeSin + dz * homeCos;
        }

        private static bool OnDeck(float x, float z) => x > -4.2f && x < 5.4f && z > 3.03f && z < 6.8f || x > 4.03f && x < 5.4f && z > .1f && z <= 3.03f;

        /// <summary>Is this on the deck of the house?</summary>
        public bool Deck(float x, float z)
        {
            if (!HasHome) return false;
            InHome(x, z, out float lx, out float lz);
            return OnDeck(lx, lz);
        }

        /// <summary>The ground, or for a guest of the house its deck and the steps to it.</summary>
        public float Height(float x, float z, bool guest = false)
        {
            float ground = world.Height(x, z);
            if (!guest || !HasHome) return ground;
            InHome(x, z, out float lx, out float lz);
            return OnDeck(lx, lz) ? Mathf.Max(ground, homeY + (lz < .6f ? Mathf.Lerp(.1f, DeckHeight, (lz - .1f) / .5f) : DeckHeight)) : ground;
        }

        public bool Wet(float x, float z) => world.Height(x, z) < WorldData.WaterLevel - .25f;

        /// <summary>
        /// May it stand here? A guest may come up to the house and on its deck; the others keep
        /// <paramref name="off"/> metres from the clearing it stands in.
        /// </summary>
        public bool Open(float x, float z, float girth, bool guest = false, float off = 0f)
        {
            if (x * x + z * z > (world.WalkRadius - 2f) * (world.WalkRadius - 2f)) return false;
            if (HasHome)
            {
                float dx = x - homeX, dz = z - homeZ, far = HomeRadius + off;
                if (dx * dx + dz * dz < far * far)
                {
                    if (!guest) return false;
                    InHome(x, z, out float lx, out float lz);
                    if (OnDeck(lx, lz)) return true;
                    // The house and all the rooms it may ever get.
                    if (lx > -8.2f - girth && lx < 5.7f + girth && lz > -7.2f - girth && lz < 3.03f) return false;
                }
            }
            float h = world.Height(x, z);
            if (h < WorldData.WaterLevel + .04f) return false;
            if (world.OnWall(x, z)) return false;
            const float step = .7f;
            float gx = world.Height(x + step, z) - h, gz = world.Height(x, z + step) - h;
            if (gx * gx + gz * gz > .85f * .85f * step * step) return false;
            return !Blocked(x, z, girth);
        }

        /// <summary>A trunk, a stone or a place where people built.</summary>
        public bool Blocked(float x, float z, float girth)
        {
            foreach (Round r in places)
                if (Within(r, x, z, girth))
                    return true;
            Round[] near = At(x, z);
            foreach (Round r in near)
                if (Within(r, x, z, girth))
                    return true;
            return false;
        }

        private static bool Within(in Round r, float x, float z, float girth)
        {
            float dx = x - r.X, dz = z - r.Z, keep = r.R + girth;
            return dx * dx + dz * dz < keep * keep;
        }

        /// <summary>Out of any trunk or stone it would be in, sideways.</summary>
        public void Push(ref float x, ref float z, float girth)
        {
            foreach (Round r in At(x, z))
            {
                float dx = x - r.X, dz = z - r.Z, keep = r.R + girth, d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d >= keep || d < 1e-3f) continue;
                x = r.X + dx / d * keep;
                z = r.Z + dz / d * keep;
            }
        }

        /// <summary>All that stands in this cell, with a rim so that the edge needs no second look.</summary>
        private Round[] At(float x, float z)
        {
            var key = new Vector2Int(Mathf.FloorToInt(x / Cell), Mathf.FloorToInt(z / Cell));
            if (cells.TryGetValue(key, out Round[] here)) return here;
            if (cells.Count > 400) cells.Clear();
            const float rim = 2f;
            trees.Clear();
            rocks.Clear();
            found.Clear();
            Scatter.Trees(world, key.x * Cell - rim, key.y * Cell - rim, Cell + 2f * rim, trees);
            Scatter.Rocks(world, key.x * Cell - rim, key.y * Cell - rim, Cell + 2f * rim, rocks);
            foreach (Plant tree in trees) found.Add(new Round { X = tree.X, Z = tree.Z, R = .2f + tree.Height * .012f });
            foreach (Rock rock in rocks)
                if (rock.Sy > .25f && rock.Sx < KindRules.BigRockMin)
                    found.Add(new Round { X = rock.X, Z = rock.Z, R = rock.Sx * .5f });
            // The big ones, up to five metres to their far end.
            stones.All(key.x * Cell - 5f, key.y * Cell - 5f, Cell + 10f, boulders);
            foreach (Boulder one in boulders) found.Add(new Round { X = one.X, Z = one.Z, R = one.Reach });
            return cells[key] = found.ToArray();
        }

        /// <summary>The way up from the ground here, over the length of the animal.</summary>
        public Vector3 Slope(float x, float z, float reach)
        {
            float gx = world.Height(x + reach, z) - world.Height(x - reach, z), gz = world.Height(x, z + reach) - world.Height(x, z - reach);
            return new Vector3(-gx, 2f * reach, -gz).normalized;
        }

        /// <summary>Can one go straight from here to there without wading or climbing? Trees do not count.</summary>
        public bool Straight(Vector2 from, Vector2 to)
        {
            float far = (to - from).magnitude;
            for (float d = 4f; d < far - 6f; d += 4f)
            {
                Vector2 at = from + (to - from) * (d / far);
                if (world.Height(at.x, at.y) < WorldData.WaterLevel + .05f || world.OnWall(at.x, at.y)) return false;
            }
            return true;
        }
    }
}
