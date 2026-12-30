using System.IO;
using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
    /// <summary>The rules of fire, making and growing.</summary>
    public sealed class CraftTests
    {
        [Test]
        public void AFireBurnsFourHoursForAPieceOfWoodThenGlowsAndGoesCold()
        {
            var fire = new Fire();
            Assert.That(fire.Burning || fire.Embers, Is.False);
            fire.Feed();
            fire.Burn(3.9f);
            Assert.That(fire.Burning, Is.True);
            fire.Burn(.2f);
            Assert.That(fire.Embers, Is.True);
            fire.Burn(5f);
            Assert.That(fire.Embers, Is.False);
            for (int i = 0; i < 9; i++) fire.Feed();
            Assert.That(fire.Fuel, Is.EqualTo(Fire.Most));
            Assert.That(fire.Takes, Is.False);

            var state = AdventureState.Begin("a");
            Assert.That(Fire.Fuelling(state, state.Me), Is.Null);
            state.Me.Bag.Add("stick", 2);
            Assert.That(Fire.Fuelling(state, state.Me)[0].Item, Is.EqualTo("stick"));
            state.Me.Bag.Add("wood");
            Assert.That(Fire.Fuelling(state, state.Me)[0].Item, Is.EqualTo("wood"));
        }

        [Test]
        public void HoursGoRoundTheDayAndAClockSetBackCountsNothing()
        {
            var data = new CraftData();
            Assert.That(data.Pass(21f), Is.Zero);
            Assert.That(data.Pass(7f), Is.EqualTo(10f).Within(.001f));
            Assert.That(data.Pass(6.9f), Is.Zero);
        }

        [Test]
        public void WateredBedsRipenAfterThreeNightsDryOnesAfterFiveAndWarmthSpeedsThem()
        {
            var data = new CraftData();
            var watered = data.BedAt("a");
            var dry = data.BedAt("b");
            watered.Sow("seed_carrot");
            dry.Sow("seed_carrot");
            data.Nights(1, false);
            for (int day = 1; day <= 3; day++)
            {
                Assert.That(watered.Ripe, Is.False);
                Assert.That(watered.Water(day), Is.True);
                Assert.That(watered.Water(day), Is.False, "once a day");
                data.Nights(day + 1, false);
            }
            Assert.That(watered.Ripe, Is.True);
            Assert.That(dry.Stage, Is.EqualTo(2));
            data.Nights(5, false);
            Assert.That(dry.Ripe, Is.False);
            data.Nights(6, false);
            Assert.That(dry.Ripe, Is.True);

            var warm = new Bed();
            warm.Sow("seed_tomato");
            warm.Water(1);
            warm.Night(1, true);
            warm.Night(2, true);
            Assert.That(warm.Ripe, Is.True);
        }

        [Test]
        public void AHarvestIsThreeOrFourCropsOftenWithASeedAndLeavesBareSoil()
        {
            var bed = new Bed { Seed = "seed_potato", Grown = 1f };
            var got = bed.Harvest(.9, .1);
            Assert.That(got[0].Item, Is.EqualTo("potato"));
            Assert.That(got[0].Count, Is.EqualTo(4));
            Assert.That(got[1].Item, Is.EqualTo("seed_potato"));
            Assert.That(bed.Empty, Is.True);

            bed = new Bed { Seed = "seed_herb", Grown = 1f };
            got = bed.Harvest(.1, .9);
            Assert.That(got.Count, Is.EqualTo(2));
            Assert.That(got[0].Count + got[1].Count, Is.EqualTo(3));
        }

        [Test]
        public void TheFirstSeedsComeOnceAndWarmHandsMakeFaster()
        {
            var state = AdventureState.Begin("a");
            Garden.Starter(state);
            Garden.Starter(state);
            Assert.That(state.Store.Count("seed_carrot"), Is.EqualTo(2));
            Assert.That(state.Store.Count("seed_herb"), Is.EqualTo(2));
            var soup = Book.Recipe("mushroom_soup");
            Assert.That(Job.Takes(soup, .25f), Is.EqualTo(soup.Seconds / 1.25f).Within(.001f));
        }

        [Test]
        public void FireJobAndBedComeBackFromTheSave()
        {
            var data = new CraftData { Hour = 17.5f };
            data.FireAt(CraftData.FireName(12f, -3f)).Feed();
            data.Jobs[Station.Campfire] = new Job { Recipe = "herb_tea", Left = 7f, Waiting = 1, X = 1f, Y = 2f, Z = 3f };
            var bed = data.BedAt("bed_1");
            bed.Sow("seed_tomato");
            bed.Water(4);
            bed.Night(4, false);
            data.Day = 5;
            var bytes = new MemoryStream();
            using (var to = new BinaryWriter(bytes)) data.Write(to);

            var back = new CraftData();
            back.Read(new BinaryReader(new MemoryStream(bytes.ToArray())));
            Assert.That(back.Hour, Is.EqualTo(17.5f));
            Assert.That(back.FireAt("12,-3").Fuel, Is.EqualTo(Fire.HoursPerWood));
            Assert.That(back.Jobs[Station.Campfire].Recipe, Is.EqualTo("herb_tea"));
            Assert.That(back.Jobs[Station.Campfire].Z, Is.EqualTo(3f));
            Assert.That(back.BedAt("bed_1").Seed, Is.EqualTo("seed_tomato"));
            Assert.That(back.BedAt("bed_1").Grown, Is.EqualTo(bed.Grown));
            Assert.That(back.Day, Is.EqualTo(5));
            Assert.That(back.BedAt("bed_1").WateredDay, Is.EqualTo(4));
        }

        [Test]
        public void TheFireBesideTheCabinIsNineMetresFromTheDoorOnDryFlatLand()
        {
            // Water on the +x side, so the fire goes to the other one.
            Sites.Fire((x, z) => x > 2f ? -2f : 1f, -.78f, 0f, 0f, 0f, out float x, out float z);
            Assert.That(x, Is.LessThan(-5.4f));
            float far = (float)System.Math.Sqrt(x * x + (z - Sites.DoorZ) * (z - Sites.DoorZ));
            Assert.That(far, Is.EqualTo(Sites.FromDoor).Within(.01f));
            // Turned right round, the same spot of the cabin is mirrored in the world.
            Sites.Out(10f, 20f, 180f, 1f, 2f, out float wx, out float wz);
            Assert.That(wx, Is.EqualTo(9f).Within(.001f));
            Assert.That(wz, Is.EqualTo(18f).Within(.001f));
        }
    }
}
