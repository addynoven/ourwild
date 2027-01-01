using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Adventure;
using Wildbrush.Core;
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
            var round = new List<Boulder>();
            for (int i = 0; i < all.Count && i < 60; i++)
            {
                Boulder one = all[i];
                looks.Add(one.Look);
                // Between two that touch one has to turn: only a single one is walked round without looking.
                boulders.All(one.X - 13f, one.Z - 13f, 26f, round);
                bool single = round.Count == 1;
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
                    // Out of its neighbour one may stand a finger's width closer.
                    Assert.That(deepest, Is.GreaterThan(single ? .999f : .95f), $"boulder {i}, side {side}: in the rock");
                    if (single) Assert.That(along, Is.GreaterThan(5.9f), $"boulder {i}, side {side}: stuck at it");
                }
                // Set down in its middle one stands beside it.
                Vector3 beside = boulders.Round(new Vector3(one.X, one.Y + .2f, one.Z), Girth);
                Assert.That(Boulders.Within(one, beside.x, beside.z, Girth), Is.GreaterThan(single ? .999f : .95f));
                // On top of it and in a cave below nothing pushes.
                var over = new Vector3(one.X, one.Y + 9f, one.Z);
                Assert.That(boulders.Round(over, Girth), Is.EqualTo(over));
            }
            Assert.That(looks.Count, Is.EqualTo(3));
        }

        [Test]
        public void TheBigRocksOfABrushAreSolidToo()
        {
            WorldData world = AdventureMaker.Whole(77);
            var boulders = new Boulders(world);
            List<Boulder> all = new List<Boulder>(), wild = new List<Boulder>(), near = new List<Boulder>();
            boulders.All(-world.WalkRadius, -world.WalkRadius, 2f * world.WalkRadius, all);
            boulders.Of(-world.WalkRadius, -world.WalkRadius, 2f * world.WalkRadius, wild);
            int painted = 0, touching = 0;
            float worst = 9f;
            int stuck = 0;
            foreach (Boulder one in all)
            {
                if (wild.Exists(w => w.X == one.X && w.Z == one.Z) || ++painted > 150) continue;
                near.Clear();
                foreach (Boulder other in all)
                    if (Mathf.Abs(other.X - one.X) < 16f && Mathf.Abs(other.Z - one.Z) < 16f) near.Add(other);
                if (near.Count > 1) touching++;
                for (int side = 0; side < 6; side++)
                {
                    float turn = side * Mathf.PI / 3f, dx = Mathf.Sin(turn), dz = Mathf.Cos(turn);
                    var feet = new Vector3(one.X - dx * 6f + dz * .4f, one.Y + .2f, one.Z - dz * 6f - dx * .4f);
                    bool free = false;
                    for (int step = 0; step < 120; step++)
                    {
                        feet += new Vector3(dx, 0f, dz) * .08f;
                        feet.y = world.Height(feet.x, feet.z);
                        feet = boulders.Round(feet, Girth);
                        float in1 = 9f;
                        foreach (Boulder other in near)
                            // One sunk deep into a slope is walked over.
                            if (world.Height(feet.x, feet.z) < other.Y + 1f)
                                in1 = Mathf.Min(in1, Boulders.Within(other, feet.x, feet.z, 0f));
                        // Set down among rocks that touch one may need a step or two to come out.
                        free |= in1 > 1f;
                        if (free) worst = Mathf.Min(worst, in1);
                        else stuck++;
                    }
                }
                Assert.That(boulders.Covers(one.X, one.Z, 0f));
            }
            Assert.That(painted, Is.GreaterThan(200));
            Assert.That(touching, Is.GreaterThan(20));
            Assert.That(worst, Is.GreaterThan(1f), "in the rock");
            Assert.That(stuck, Is.LessThan(100), "steps until one was free");
        }

        [Test]
        public void OnASlopeNoSideOfABoulderHangsInTheAir()
        {
            WorldData world = AdventureMaker.Whole(77);
            var all = new List<Boulder>();
            new Boulders(world).All(-world.WalkRadius, -world.WalkRadius, 2f * world.WalkRadius, all);
            int sloping = 0;
            foreach (Boulder one in all)
            {
                float worst = 0f;
                for (float dz = -5f; dz <= 5f; dz += .5f)
                for (float dx = -5f; dx <= 5f; dx += .5f)
                    if (Boulders.Within(one, one.X + dx, one.Z + dz, 0f) < 1f)
                        worst = Mathf.Max(worst, one.Y - world.Height(one.X + dx, one.Z + dz));
                Assert.That(worst, Is.LessThan(.25f), $"at {one.X:F0} {one.Z:F0}");
                if (world.Height(one.X, one.Z) - one.Y > .7f) sloping++;
            }
            Assert.That(sloping, Is.GreaterThan(5), "some lie on a slope");
        }

        [Test]
        public void NoneLiesOnTheWayOrAtAPlace()
        {
            foreach (int seed in new[] { 77, 3 })
            {
                WorldData world = AdventureMaker.Whole(seed);
                ForestPath way = ForestPath.Of(world);
                var all = new List<Boulder>();
                new Boulders(world).All(-world.WalkRadius, -world.WalkRadius, 2f * world.WalkRadius, all);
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
