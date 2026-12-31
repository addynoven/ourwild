using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Adventure;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>The big boulders of the woods: the walker goes round them and none lies on the way.</summary>
    public sealed class BouldersTests
    {
        private const float Girth = .3f;

        [Test]
        public void OneWalksRoundABoulderAndNeverThroughIt()
        {
            WorldData world = AdventureMaker.Whole(77);
            var boulders = new Boulders(world);
            var all = new List<Boulder>();
            boulders.Of(-500f, -500f, 1000f, all);
            Assert.That(all.Count, Is.InRange(60, 900));
            var looks = new HashSet<int>();
            for (int i = 0; i < all.Count && i < 60; i++)
            {
                Boulder one = all[i];
                looks.Add(one.Look);
                for (int side = 0; side < 6; side++)
                {
                    // Straight at it, a little past its middle: one slides along it and comes out behind.
                    float turn = side * Mathf.PI / 3f, dx = Mathf.Sin(turn), dz = Mathf.Cos(turn);
                    var feet = new Vector3(one.X - dx * 7f + dz * .9f, one.Y + .2f, one.Z - dz * 7f - dx * .9f);
                    float deepest = 9f, along = 0f;
                    for (int step = 0; step < 900 && along < 6f; step++)
                    {
                        feet = boulders.Round(feet + new Vector3(dx, 0f, dz) * .08f, Girth);
                        deepest = Mathf.Min(deepest, Boulders.Within(one, feet.x, feet.z, Girth));
                        along = (feet.x - one.X) * dx + (feet.z - one.Z) * dz;
                    }
                    Assert.That(deepest, Is.GreaterThan(.999f), $"boulder {i}, side {side}: in the rock");
                    Assert.That(along, Is.GreaterThan(5.9f), $"boulder {i}, side {side}: stuck at it");
                }
                // Set down in its middle one stands beside it.
                Vector3 beside = boulders.Round(new Vector3(one.X, one.Y + .2f, one.Z), Girth);
                Assert.That(Boulders.Within(one, beside.x, beside.z, Girth), Is.GreaterThan(.999f));
                // On top of it and in a cave below nothing pushes.
                var over = new Vector3(one.X, one.Y + 9f, one.Z);
                Assert.That(boulders.Round(over, Girth), Is.EqualTo(over));
            }
            Assert.That(looks.Count, Is.EqualTo(3));
        }

        [Test]
        public void NoneLiesOnTheWayOrAtAPlace()
        {
            foreach (int seed in new[] { 77, 3 })
            {
                WorldData world = AdventureMaker.Whole(seed);
                ForestPath way = ForestPath.Of(world);
                var all = new List<Boulder>();
                new Boulders(world).Of(-world.WalkRadius, -world.WalkRadius, 2f * world.WalkRadius, all);
                foreach (Boulder one in all)
                {
                    for (int i = 0; i < way.Pieces; i++)
                    {
                        way.Piece(i, out float x, out float z);
                        Assert.That(Boulders.Within(one, x, z, Girth), Is.GreaterThan(1f), $"map {seed}: on the way at {x:F0} {z:F0}");
                    }
                    foreach (MapPlace place in world.Spots)
                        if (place.Type == PlaceType.Cabin || place.Type == PlaceType.Start || place.Type == PlaceType.Cave || place.Type == PlaceType.Ruin)
                            Assert.That(Boulders.Within(one, place.X, place.Z, Girth), Is.GreaterThan(1f), $"map {seed}: on the {place.Type}");
                }
            }
        }
    }
}
