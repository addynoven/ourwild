using NUnit.Framework;
using UnityEngine;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
    public class CarCamRulesTests
    {
        private static readonly Vector3 Pivot = new Vector3(10f, CarCamRules.Over, -4f);

        private static bool Inside(Vector3 p, float yaw)
        {
            float a = yaw * Mathf.Deg2Rad;
            Vector3 d = p - Pivot;
            float side = d.x * Mathf.Cos(a) - d.z * Mathf.Sin(a), along = d.x * Mathf.Sin(a) + d.z * Mathf.Cos(a);
            return Mathf.Abs(side) < CarCamRules.Wide / 2f && Mathf.Abs(along) < CarCamRules.Long / 2f
                && p.y < CarCamRules.High;
        }

        [Test]
        public void ItIsBehindAndAboveWhenNothingIsBetween()
        {
            CarCamRules.Choose(Pivot, 0f, CarCamRules.Elevation, CarCamRules.Far, p => false, out float up, out float far);
            Vector3 eye = CarCamRules.Place(Pivot, 0f, up, far);
            Assert.AreEqual(CarCamRules.Far, far, .001f);
            Assert.Less(eye.z, Pivot.z - 5f);
            Assert.Greater(eye.y, Pivot.y + 1f);
            Assert.AreEqual(Pivot.x, eye.x, .001f);
        }

        [Test]
        public void ItIsPulledInBeforeWhatIsBetween()
        {
            System.Func<Vector3, bool> wall = p => p.z < Pivot.z - 5f;
            CarCamRules.Choose(Pivot, 0f, CarCamRules.Elevation, CarCamRules.Far, wall, out float up, out float far);
            Assert.AreEqual(CarCamRules.Elevation, up);
            Assert.Less(far, CarCamRules.Far);
            Assert.IsFalse(wall(CarCamRules.Place(Pivot, 0f, up, far)));
        }

        [Test]
        public void ItGoesUpRatherThanIntoTheCar()
        {
            System.Func<Vector3, bool> wall = p => p.z < Pivot.z - 2.2f;
            CarCamRules.Choose(Pivot, 0f, CarCamRules.Elevation, CarCamRules.Far, wall, out float up, out float far);
            Assert.Greater(up, CarCamRules.Elevation);
            Assert.GreaterOrEqual(far, CarCamRules.Nearest);
            Assert.IsFalse(wall(CarCamRules.Place(Pivot, 0f, up, far)));
        }

        [Test]
        public void ItIsNeverInsideTheCarEvenWithEverythingInTheWay()
        {
            for (float yaw = 0f; yaw < 360f; yaw += 15f)
            {
                CarCamRules.Choose(Pivot, yaw, CarCamRules.Lowest, CarCamRules.Far, p => true, out float up, out float far);
                Assert.IsFalse(Inside(CarCamRules.Place(Pivot, yaw, up, far), 0f));
                Assert.IsFalse(Inside(CarCamRules.Place(Pivot, yaw, CarCamRules.Lowest, CarCamRules.Nearest), 0f));
            }
        }

        [Test]
        public void ThePictureStandsTheWholeCarOffTheMiddle()
        {
            var car = new Vector3(3f, 2f, 7f);
            foreach (int side in new[] { -1, 1 })
            foreach (float round in new[] { 40f, 140f, -40f, -140f })
            {
                CarCamRules.Picture(car, 25f, round, 40f, .42f, side, out Vector3 eye, out Vector3 at);
                Vector3 ahead = (at - eye).normalized;
                var right = new Vector3(ahead.z, 0f, -ahead.x).normalized;
                float half = Mathf.Tan(20f * Mathf.Deg2Rad) * 16f / 9f;
                float a = 25f * Mathf.Deg2Rad;
                var nose = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                var flank = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a));
                float least = 1f, most = -1f, middle = 0f;
                foreach (int x in new[] { -1, 1 })
                foreach (int z in new[] { -1, 1 })
                foreach (float y in new[] { 0f, CarCamRules.High })
                {
                    Vector3 p = car + flank * (x * CarCamRules.Wide / 2f) + nose * (z * CarCamRules.Long / 2f) + Vector3.up * y - eye;
                    float u = Vector3.Dot(p, right) / (Vector3.Dot(p, ahead) * half);
                    least = Mathf.Min(least, u);
                    most = Mathf.Max(most, u);
                    middle += u / 8f;
                }
                Assert.Greater(least, -.95f);
                Assert.Less(most, .95f);
                Assert.Greater(most - least, .6f, "the car is too small");
                Assert.Greater(middle * side, .2f, "the car is in the middle");
            }
        }
    }
}
