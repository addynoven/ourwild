using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
    public sealed class ValleyShareTests
    {
        private readonly List<string> asked = new List<string>();
        private string kept, said;
        private ShareEnd? end;
        private int made;
        /// <summary>The server's answers to come, in order; 0 is "not reached".</summary>
        private Queue<int> answers;

        [SetUp]
        public void Fresh()
        {
            asked.Clear();
            kept = "";
            made = 0;
        }

        private void Share(params int[] statuses)
        {
            answers = new Queue<int>(statuses);
            end = null;
            said = null;
            new ValleyShare
            {
                Ask = (method, path, body, then) =>
                {
                    asked.Add(method + " " + path.Split('?')[0]);
                    int status = answers.Dequeue();
                    then(new StoreAnswer
                    {
                        Status = status,
                        Body = method == "POST" && status == 201 ? Encoding.UTF8.GetBytes("{\"code\":\"" + (++made == 1 ? "KFMRTWXB" : "ABCDEFGH") + "\"}") : null
                    });
                },
                Recall = () => kept,
                Remember = words => kept = words,
                Land = () => new byte[] { 1 },
                Wanted = () => true,
                Done = (how, words, land) => (end, said) = (how, words),
            }.Run("Ana", "Ana's valley");
        }

        [Test]
        public void TheSameAdventureGivesTheSameCode()
        {
            Share(201, 200);
            Assert.AreEqual((ShareEnd.Shared, "KFMRTWXB"), (end.Value, said));
            Share(200);
            Assert.AreEqual((ShareEnd.GoBack, "KFMRTWXB"), (end.Value, said));
            Assert.AreEqual("GET /valley/KFMRTWXB", asked[asked.Count - 1], "nothing is written over it");
            Assert.AreEqual(1, made);
        }

        [Test]
        public void ARetryKeepsTheCodeAndSendsOnlyTheLand()
        {
            Share(201, 0);
            Assert.AreEqual((ShareEnd.Failed, ValleyShare.NotSent), (end.Value, said));
            asked.Clear();
            Share(200);
            Assert.AreEqual((ShareEnd.Shared, "KFMRTWXB"), (end.Value, said));
            CollectionAssert.AreEqual(new[] { "PUT /valley/KFMRTWXB/land" }, asked);
        }

        [Test]
        public void ALandThatArrivedAfterAllIsNotSentOver()
        {
            Share(201, 0);
            Share(409);
            Assert.AreEqual((ShareEnd.GoBack, "KFMRTWXB"), (end.Value, said));
            Assert.AreEqual("KFMRTWXB", kept);
        }

        [Test]
        public void AValleyTheServerDoesNotKnowGetsANewOne()
        {
            Share(201, 200);
            Share(404, 201, 200);
            Assert.AreEqual((ShareEnd.Shared, "ABCDEFGH"), (end.Value, said));
            Assert.AreEqual("ABCDEFGH", kept);
        }

        [Test]
        public void AServerNotReachedChangesNothing()
        {
            Share(201, 200);
            foreach (int status in new[] { 0, 500, 429 })
            {
                Share(status);
                Assert.AreEqual((ShareEnd.Failed, ValleyShare.NotReached), (end.Value, said));
                Assert.AreEqual("KFMRTWXB", kept);
            }
            Assert.AreEqual(1, made);
        }

        [Test]
        public void TheLinkAndTheInvitationGiveTheCode()
        {
            string link = ValleyPageRules.Link("KFMRTWXB");
            Assert.AreEqual("https://addynoven.github.io/ourwild/play/?valley=KFMR-TWXB", link);
            Assert.AreEqual("KFMRTWXB", ValleyPageRules.FromLink(link));
            Assert.AreEqual("KFMRTWXB", ValleyPageRules.FromLink("http://x/play/?a=1&valley=kfmrtwxb#top"));
            foreach (string bad in new[] { "http://x/?valley=KFMR", "http://x/?valley=KFMR-TWX1", "http://x/?valley=KFMR-TWXBB", "http://x/?valley=KFMO-TWXB", "http://x/", null })
                Assert.IsNull(ValleyPageRules.FromLink(bad), bad);
            string invitation = ValleyPageRules.Invitation("KFMRTWXB");
            StringAssert.Contains(link, invitation);
            StringAssert.Contains("Code: KFMR-TWXB", invitation);
            Assert.AreEqual("KFMRTWXB", ValleyPageRules.Code(invitation));
            Assert.AreEqual("KFMRTWXB", ValleyPageRules.Code(ValleyPageRules.Sharing("KFMRTWXB")));
            Assert.AreEqual("KFMRTWXB", ValleyPageRules.Code(link), "the link alone, pasted");
        }
    }
}
