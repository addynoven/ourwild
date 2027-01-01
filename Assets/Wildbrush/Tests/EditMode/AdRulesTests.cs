using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
    public sealed class AdRulesTests
    {
        [Test]
        public void EverySceneHasItsOwnNameAndCanBeAskedAlone()
        {
            Assert.AreEqual(AdRules.Scenes.Length, AdRules.Scenes.Distinct().Count());
            Assert.AreEqual(11, AdRules.Scenes.Length);
            Assert.IsTrue(AdRules.Wanted(null, AdRules.Chop));
            Assert.IsTrue(AdRules.Wanted(AdRules.Chop, AdRules.Chop));
            Assert.IsFalse(AdRules.Wanted(AdRules.Chop, AdRules.Drive));
            Assert.IsTrue(AdRules.Known(AdRules.Lanterns));
            Assert.IsFalse(AdRules.Known("picnic"));
        }

        [Test]
        public void ASceneIsFourToSixSeconds()
        {
            Assert.AreEqual(4f, AdRules.Seconds(1f));
            Assert.AreEqual(6f, AdRules.Seconds(20f));
            Assert.IsTrue(AdRules.Long(5f));
            Assert.IsFalse(AdRules.Long(2f));
            Assert.IsFalse(AdRules.Long(7f));
        }

        [Test]
        public void NobodyStandsInAnother()
        {
            Assert.IsTrue(AdRules.Spaced(new[] { Vector3.zero, new Vector3(1f, 0f, 0f), new Vector3(0f, 0f, 1f) }));
            Assert.IsFalse(AdRules.Spaced(new[] { Vector3.zero, new Vector3(.3f, 5f, .2f) }));
        }

        [Test]
        public void ATrunkInTheWayHidesAFriend()
        {
            var eye = new Vector3(0f, 2f, 0f);
            var friend = new Vector3(0f, 0f, 10f);
            Assert.IsFalse(AdRules.Sees(eye, friend, new[] { new Vector2(.2f, 5f) }, .9f));
            Assert.IsTrue(AdRules.Sees(eye, friend, new[] { new Vector2(3f, 5f), new Vector2(0f, 14f) }, .9f));
        }
    }
}
