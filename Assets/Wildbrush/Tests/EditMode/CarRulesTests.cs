using System;
using NUnit.Framework;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
    public sealed class CarRulesTests
    {
        private sealed class Land : ICarLand
        {
            public Func<float, float, float> Shape = (x, z) => 2f;
            public Func<float, float, bool> Stone = (x, z) => false;
            public float Height(float x, float z) => Shape(x, z);
            public float Depth(float x, float z) => -Shape(x, z);
            public bool Solid(float x, float z, float radius) => Stone(x, z);
        }

        private static CarState Drive(Land land, CarState car, float gas, float turn, float seconds)
        {
            for (float t = 0f; t < seconds; t += 1f / 30f) car = CarRules.Step(land, car, gas, turn, 1f / 30f);
            return car;
        }

        [Test]
        public void ItDrivesOnFlatGroundAndStopsBeforeAStone()
        {
            Assert.Greater(Drive(new Land(), default, 1f, 0f, 10f).Z, 60f);
            CarState stopped = Drive(new Land { Stone = (x, z) => z > 20f }, default, 1f, 0f, 10f);
            Assert.That(stopped.Z, Is.InRange(17f, 20f));
        }

        [Test]
        public void ItStopsAtABankItCouldNotComeBackUp()
        {
            // Flat till 20 m, then down at 60 degrees into a ditch.
            var land = new Land { Shape = (x, z) => 8f - Math.Max(0f, Math.Min(6f, (z - 20f) * 1.7f)) };
            CarState car = Drive(land, default, 1f, 0f, 10f);
            Assert.Less(car.Z, 22f);
            Assert.Less(Drive(land, car, -1f, 0f, 5f).Z, car.Z - 5f, "it backs away again");
        }

        [Test]
        public void AGentleHillIsNoHindrance()
        {
            var land = new Land { Shape = (x, z) => 2f + Math.Abs(z - 30f) * .4f };
            Assert.Greater(Drive(land, default, 1f, 0f, 20f).Z, 60f);
        }

        [Test]
        public void PushedFreeItStandsLevel()
        {
            // In a ditch along z, four metres wide, with flat land beside it.
            var land = new Land { Shape = (x, z) => 8f - Math.Max(0f, 4f - Math.Abs(x) * 1.6f) };
            var car = new CarState { X = 1.2f, Yaw = 90f };
            Assert.Greater(CarRules.Lean(land, car.X, car.Z, car.Yaw), CarRules.Level);
            Assert.IsTrue(CarRules.Push(land, ref car));
            Assert.LessOrEqual(CarRules.Lean(land, car.X, car.Z, car.Yaw), CarRules.Level);
        }

        [Test]
        public void ItNeverStandsWhereItCannotLeave()
        {
            bool Leaves(Land land)
            {
                foreach (bool out_ in CarRules.Leaving(land, default))
                    if (out_) return true;
                return false;
            }
            Assert.IsTrue(Leaves(new Land()));
            Assert.IsFalse(Leaves(new Land { Stone = (x, z) => x * x + z * z > 9f }), "a ring of trees");
            // One gap in the ring, behind it.
            Assert.IsTrue(Leaves(new Land { Stone = (x, z) => x * x + z * z > 9f && x * x + z * z < 64f && !(z < 0f && Math.Abs(x) < 1.5f) }));
        }

        [Test]
        public void ItSlidesOffATrunkAndGoesOn()
        {
            foreach (float off in new[] { 0f, .5f, -.8f })
            {
                float at = off;
                var land = new Land { Stone = (x, z) => (x - at) * (x - at) + (z - 15f) * (z - 15f) < 1.4f };
                Assert.Greater(Drive(land, default, 1f, 0f, 14f).Z, 20f, "a trunk " + off + " beside the middle");
            }
        }
    }
}
