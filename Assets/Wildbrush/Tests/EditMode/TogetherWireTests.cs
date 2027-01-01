using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
    public sealed class TogetherWireTests
    {
        private static TogetherChanges Changes()
        {
            var changes = new TogetherChanges { Places = 80 };
            changes.Store.Add(new Need("wood", -3));
            changes.Built.Add("kitchen_1");
            changes.Known.Add("tower");
            changes.Found.Add(new Entry { Id = "pike", Day = 2, Count = 1 });
            changes.Numbers.Add(new NumberChange("did.fed", true, 1));
            return changes;
        }

        private static List<byte[]> All() => new List<byte[]>
        {
            TogetherMessages.Here(new TogetherPose { X = 1.5f, Y = 2, Z = -3, Yaw = 350, Pitch = -20, Held = "axe", Deed = "", Flags = TogetherFlags.Lantern }),
            TogetherMessages.Hello(true, false, 2, 5),
            TogetherMessages.Welcome(new TogetherWelcome
            {
                Version = 3, Length = 100, Taken = 2, Bag = TogetherBags.Pack(AdventureState.Begin("x").Me.Bag),
                Given = new List<(int, List<Need>)> { (2, new List<Need> { new Need("wood", 4) }) },
            }),
            TogetherMessages.Wish(new TogetherWish { Number = 1, Players = 2, Changes = Changes() }),
            TogetherMessages.Now(new TogetherNow { Turn = 2, Version = 4, From = 1, Number = 1, Changes = Changes(), Given = new List<Need> { new Need("stone", 1) } }),
            TogetherMessages.Clock(new TogetherClock { Day = 3, Hour = 21.5f, Asleep = 1, Here = 2 }),
            TogetherMessages.Told(new TogetherTold { What = "lit", Which = "stove", Amount = 1, X = 2, Y = 3, Z = 4 }),
            TogetherMessages.BagIs(2, TogetherBags.Pack(AdventureState.Begin("x").Me.Bag)),
        };

        private static bool Reads(byte[] m) =>
            TogetherMessages.TryHere(m, out _) || TogetherMessages.TryHello(m, out _) || TogetherMessages.TryWelcome(m, out _) ||
            TogetherMessages.TryWish(m, out _) || TogetherMessages.TryNow(m, out _) || TogetherMessages.TryClock(m, out _) ||
            TogetherMessages.TryTold(m, out _) || TogetherMessages.TryBagIs(m, out _);

        [Test]
        public void WhatIsWrittenIsRead()
        {
            foreach (byte[] message in All()) Assert.That(Reads(message), Is.True, "kind " + message[0]);
            Assert.That(TogetherMessages.TryNow(All()[4], out TogetherNow now));
            Assert.That(now.Changes.Store[0].Count, Is.EqualTo(-3));
            Assert.That(now.Changes.Found[0].Id, Is.EqualTo("pike"));
            Assert.That(now.Given[0].Item, Is.EqualTo("stone"));
            Assert.That(TogetherMessages.TryHere(All()[0], out TogetherPose pose));
            Assert.That(pose.Yaw, Is.EqualTo(-10).Within(.01));
            Assert.That(pose.Held, Is.EqualTo("axe"));
        }

        [Test]
        public void CutAndBrokenOnesAreDropped()
        {
            foreach (byte[] message in All())
                for (int length = 0; length < message.Length; length++)
                {
                    var cut = new byte[length];
                    Array.Copy(message, cut, length);
                    Assert.That(Reads(cut), Is.False, "kind " + message[0] + " cut at " + length);
                }
            var random = new Random(1);
            for (int i = 0; i < 20000; i++)
            {
                var noise = new byte[random.Next(1, 200)];
                random.NextBytes(noise);
                noise[0] = (byte)random.Next(1, 12);
                Assert.DoesNotThrow(() => Reads(noise));
            }
            foreach (byte[] message in All())
                for (int i = 1; i + 4 <= message.Length; i++)
                {
                    var broken = (byte[])message.Clone();
                    BitConverter.GetBytes(int.MaxValue).CopyTo(broken, i);
                    Assert.DoesNotThrow(() => Reads(broken));
                }
            Assert.That(TogetherBags.Unpack(new byte[] { 1, 2, 3 }, new Bag(1)), Is.False);
        }

        [Test]
        public void TheBagsAreKept()
        {
            var bags = new TogetherBags();
            Bag bag = AdventureState.Begin("x").Me.Bag;
            bag.Add("wood", 5);
            bags.Keep("k", "Ben", TogetherBags.Pack(bag));
            var bytes = new MemoryStream();
            bags.Write(new BinaryWriter(bytes));
            var again = new TogetherBags();
            again.Read(new BinaryReader(new MemoryStream(bytes.ToArray())));
            var read = new Bag(1);
            Assert.That(TogetherBags.Unpack(again.Of("k"), read));
            Assert.That(read.Count("wood"), Is.EqualTo(5));
        }

        private static List<string> Texts(IWire wire)
        {
            var texts = new List<string>();
            while (wire.Take(out string text, out _))
                if (text != null)
                    texts.Add(text);
            return texts;
        }

        private static string Say(string deed, string key, string code = null) =>
            "{\"do\":\"" + deed + "\",\"v\":1,\"name\":\"Ana\",\"key\":\"" + new string(key[0], 32) + "\",\"code\":\"" + code + "\"}";

        [Test]
        public void ASocketNobodyAnswersIsLostAndHoldsNothingUp()
        {
            using var wire = new SocketWire();
            var watch = Stopwatch.StartNew();
            wire.Open("ws://127.0.0.1:1/play");
            Assert.That(watch.ElapsedMilliseconds, Is.LessThan(500));
            while (wire.State == WireState.Opening && watch.ElapsedMilliseconds < 10000) Thread.Sleep(10);
            Assert.That(wire.State, Is.EqualTo(WireState.Lost));
        }
    }
}
