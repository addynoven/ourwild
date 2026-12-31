using System.IO;
using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
    /// <summary>Without a room playing together must not be there at all.</summary>
    public sealed class TogetherAloneTests
    {
        /// <summary>What happens in a frame needs the engine; that it returns at once there is seen in the code alone.</summary>
        [Test]
        public void ThePartWritesNoBlockAndHoldsNothingUp()
        {
            var part = new Together();
            var bytes = new MemoryStream();
            part.Write(new BinaryWriter(bytes));
            Assert.That(bytes.Length, Is.Zero);
            Assert.That(part.Follows, Is.False);
            Assert.That(part.MaySleep(), Is.True);
            Assert.That(Together.Friends, Is.Empty);
        }

        [Test]
        public void KeptBagsStayWhenOnePlaysAloneAgain()
        {
            var bags = new TogetherBags();
            bags.Keep("k", "Ben", TogetherBags.Pack(AdventureState.Begin("x").Me.Bag));
            var saved = new MemoryStream();
            bags.Write(new BinaryWriter(saved));
            var part = new Together();
            part.Read(new BinaryReader(new MemoryStream(saved.ToArray())));
            var again = new MemoryStream();
            part.Write(new BinaryWriter(again));
            Assert.That(again.ToArray(), Is.EqualTo(saved.ToArray()));
        }

        [Test]
        public void ComparingLeavesTheSaveAsItWas()
        {
            AdventureState state = AdventureState.Begin("x");
            state.Store.Add("wood", 4);
            state.Note("pike");
            state.Numbers["fox"] = .5;
            byte[] before = state.Write();
            var copy = new TogetherHostCopy(state);
            Assert.That(copy.Compare(state), Is.Null);
            TogetherShared.Of(state).PutInto(state);
            Assert.That(state.Write(), Is.EqualTo(before));
            Assert.That(AdventureState.Read(before).Write(), Is.EqualTo(before));
        }
    }
}
