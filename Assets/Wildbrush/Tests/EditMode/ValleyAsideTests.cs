using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Adventure.Play;
using Wildbrush.Explore;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>Who comes where another stands, stands beside.</summary>
    public sealed class ValleyAsideTests
    {
        private static readonly Vector3 Spot = new Vector3(40f, 0f, 40f);

        private static Explorer Walker(System.Func<float, float, float> land = null) =>
            new Explorer(new WorldData(5), Spot, 0f) { Earthbound = true, Solids = p => p, Land = land ?? ((x, z) => 0f) };

        private static Friend At(Vector3 at, bool seen = true) => new Friend { Here = true, Seen = seen, X = at.x, Y = at.y, Z = at.z };

        private static Explorer Come(int seat, List<Friend> there, System.Func<Vector3, bool> fires = null, System.Func<float, float, float> land = null)
        {
            Explorer walker = Walker(land);
            walker.Put(Spot, 0f, 0f, false);
            new Aside().Tick(walker, there, seat, fires, .05f);
            return walker;
        }

        private static float Apart(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        [Test]
        public void EverySeatStandsBesideAnotherWay()
        {
            var stood = new List<Vector3> { Spot };
            for (int seat = 0; seat < 4; seat++)
            {
                Vector3 now = Come(seat, new List<Friend> { At(Spot) }).Position;
                Assert.AreEqual(Aside.Far, Apart(now, Spot), .01f, "seat " + seat);
                Assert.AreEqual(Spot.y, now.y, .01f);
                foreach (Vector3 other in stood) Assert.Greater(Apart(now, other), Aside.Near, "seat " + seat);
                stood.Add(now);
            }
        }

        [Test]
        public void WhoHasRoomStaysAndSoDoesWhoWasThere()
        {
            Assert.AreEqual(Spot, Come(1, new List<Friend> { At(Spot + new Vector3(2f, 0f, 0f)) }).Position);
            Assert.AreEqual(Spot, Come(1, new List<Friend>()).Position);

            // Alone at first; one who walks up to who stands there does not push.
            Explorer walker = Walker();
            walker.Put(Spot, 0f, 0f, false);
            var aside = new Aside();
            var friends = new List<Friend> { At(Spot + new Vector3(5f, 0f, 0f)) };
            aside.Tick(walker, friends, 1, null, .05f);
            friends[0].X = Spot.x;
            aside.Tick(walker, friends, 1, null, .05f);
            Assert.AreEqual(Spot, walker.Position);
        }

        [Test]
        public void WhereAFriendIsMayBeHeardALittleLater()
        {
            Explorer walker = Walker();
            walker.Put(Spot, 0f, 0f, false);
            var aside = new Aside();
            var friends = new List<Friend> { At(Spot, seen: false) };
            aside.Tick(walker, friends, 2, null, .05f);
            Assert.AreEqual(Spot, walker.Position);
            friends[0].Seen = true;
            aside.Tick(walker, friends, 2, null, .05f);
            Assert.AreEqual(Aside.Far, Apart(walker.Position, Spot), .01f);
        }

        [Test]
        public void WhoIsPutWhereAnotherStandsStepsBeside()
        {
            Explorer walker = Walker();
            walker.Put(Spot, 0f, 0f, false);
            var aside = new Aside();
            Vector3 cabin = Spot + new Vector3(20f, 0f, 0f);
            var friends = new List<Friend> { At(cabin) };
            aside.Tick(walker, friends, 3, null, .05f);
            walker.Put(cabin, 0f, 0f, false);
            aside.Tick(walker, friends, 3, null, .05f);
            Assert.AreEqual(Aside.Far, Apart(walker.Position, cabin), .01f);
        }

        [Test]
        public void NotIntoWaterAFireOrUpAStep()
        {
            var one = new List<Friend> { At(Spot) };
            // Seat 1 would go toward rising x first.
            Assert.Greater(Come(1, one).Position.x, Spot.x + 1f);
            foreach (float there in new[] { WorldData.WaterLevel - .6f, 1.5f })
            {
                Vector3 now = Come(1, one, land: (x, z) => x > Spot.x + .5f ? there : 0f).Position;
                Assert.Less(now.x, Spot.x + .5f);
                Assert.AreEqual(Aside.Far, Apart(now, Spot), .01f);
            }
            Vector3 past = Come(1, one, fires: at => at.x > Spot.x + .5f).Position;
            Assert.Less(past.x, Spot.x + .5f);
            Assert.AreEqual(Aside.Far, Apart(past, Spot), .01f);
        }

        [Test]
        public void NotIntoAWall()
        {
            var one = new List<Friend> { At(Spot) };
            Explorer walker = Walker();
            walker.Add(new Wall());
            walker.Put(Spot, 0f, 0f, false);
            new Aside().Tick(walker, one, 1, null, .05f);
            Assert.Less(walker.Position.x, Spot.x + .5f);
            Assert.AreEqual(Aside.Far, Apart(walker.Position, Spot), .01f);
        }

        /// <summary>Thin, half a metre to the side: not to be stepped over.</summary>
        private sealed class Wall : Building
        {
            public override float Yaw => 0f;
            public override bool Indoors(Vector3 feet) => false;
            public override bool Blocked(Vector3 feet, float girth, bool leaving) => Mathf.Abs(feet.x - (Spot.x + .5f)) < .15f;
        }
    }
}
