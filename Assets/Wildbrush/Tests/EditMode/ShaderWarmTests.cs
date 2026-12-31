using System.IO;
using System.Linq;
using NUnit.Framework;
using Wildbrush.Scenery;

namespace Wildbrush.Tests
{
    public sealed class ShaderWarmTests
    {
        [Test]
        public void EveryShaderOfTheGameIsWarmed()
        {
            // Tests run at the project's root.
            var there = Directory.GetFiles("Assets/Wildbrush/Features", "*.shader", SearchOption.AllDirectories)
                .Select(path => path.Replace('\\', '/'))
                .Select(path => path.Substring(path.LastIndexOf("/Resources/") + "/Resources/".Length))
                .Select(path => path.Substring(0, path.Length - ".shader".Length))
                .OrderBy(x => x);
            CollectionAssert.AreEqual(there.ToArray(), ShaderWarm.Shaders.OrderBy(x => x).ToArray());
        }
    }
}
