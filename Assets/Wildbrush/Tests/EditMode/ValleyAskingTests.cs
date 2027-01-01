using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
    public sealed class ValleyAskingTests
    {
        [Test]
        public void ThreeAreAskedAtATimeAndAllInTheEnd()
        {
            var asking = new ValleyAsking();
            var open = new List<Action>();
            int sent = 0, told = 0;
            for (int i = 0; i < 10; i++) asking.Add("valley" + i, done => { sent++; open.Add(done); }, () => told++);
            asking.Add("valley0", done => Assert.Fail("asked twice"), () => told++);
            Assert.AreEqual(ValleyAsking.AtOnce, sent);
            while (open.Count > 0)
            {
                Assert.LessOrEqual(open.Count, ValleyAsking.AtOnce);
                Action done = open[0];
                open.RemoveAt(0);
                done();
            }
            Assert.AreEqual(10, sent);
            Assert.AreEqual(11, told);
        }

        [Test]
        public void OnlyTheServersOwnNotFoundForgets()
        {
            byte[] unknown = Encoding.UTF8.GetBytes("{\"error\":\"unknown\"}");
            Assert.IsTrue(ValleyAsking.Gone(404, unknown));
            Assert.IsFalse(ValleyAsking.Gone(429, unknown));
            Assert.IsFalse(ValleyAsking.Gone(0, null), "no line");
            Assert.IsFalse(ValleyAsking.Gone(500, unknown));
            Assert.IsFalse(ValleyAsking.Gone(404, Encoding.UTF8.GetBytes("<html>not here</html>")));
            Assert.IsFalse(ValleyAsking.Gone(404, null));
        }
    }
}
