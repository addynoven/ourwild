using System.IO;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Scenery;

namespace Wildbrush.Tests
{
    public sealed class FineModelsTests
    {
        private const string Resources = "Assets/Wildbrush/Features/Scenery/Models/Resources/";

        [TearDown]
        public void Off() => FineModels.On = false;

        [Test]
        public void EveryFinerModelHasOneOfTodaysBesideIt()
        {
            string[] fine = Directory.GetFiles(Resources + FineModels.Folder, "*.fbx");
            Assert.Greater(fine.Length, 0);
            foreach (string path in fine) Assert.IsTrue(File.Exists(Resources + "Models/" + Path.GetFileName(path)), path);
        }

        [Test]
        public void WornRocksCoverTheGroundOfThePlainOnes()
        {
            foreach (RockFamily family in System.Enum.GetValues(typeof(RockFamily)))
                for (int v = 0; v < RockShapes.Variants(family); v++)
                {
                    FineModels.On = false;
                    RockMesh plain = RockShapes.Get(family, v);
                    FineModels.On = true;
                    RockMesh worn = RockShapes.Get(family, v);
                    Assert.AreNotSame(plain, worn);
                    Assert.AreEqual(plain.Height, worn.Height, 1e-5f);
                    Vector2 a = Wide(plain), b = Wide(worn);
                    // wider rounds draw an edge in a little, and the stronger unevenness lets it out a little
                    Assert.AreEqual(a.x, b.x, .12f, family + " " + v);
                    Assert.AreEqual(a.y, b.y, .12f, family + " " + v);
                    FineModels.On = false;
                    Assert.AreSame(plain, RockShapes.Get(family, v));
                }
        }

        private static Vector2 Wide(RockMesh mesh)
        {
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (int i in mesh.Triangles)
            {
                Vector3 p = mesh.Points[i];
                x0 = Mathf.Min(x0, p.x);
                x1 = Mathf.Max(x1, p.x);
                z0 = Mathf.Min(z0, p.z);
                z1 = Mathf.Max(z1, p.z);
            }
            return new Vector2(x1 - x0, z1 - z0);
        }
    }
}
