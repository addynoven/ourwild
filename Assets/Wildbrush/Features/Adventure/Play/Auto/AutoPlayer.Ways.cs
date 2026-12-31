using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play
{
    /// <summary>The way of <c>-ways</c>: home from the fire again and again while the cabin grows, to see whether one is ever held up.</summary>
    internal sealed partial class AutoPlayer
    {
        private IEnumerator Ways()
        {
            Hour(15f);
            List<Vector3> spots = FireSpots();
            Vector3 room = Home(.2f, .6f, 1.2f);
            var cards = new List<UpgradeCard>();
            foreach (UpgradeCard card in Book.Cards)
                if (CabinRooms.Of(card.Id) != null) cards.Add(card);
            for (int i = 0; i < 30; i++)
            {
                // The last spot is inside; every trip starts a little beside the one before.
                Vector3 from = spots[i % (spots.Count - 1)] + new Vector3(Mathf.Sin(i * 2.4f), 0f, Mathf.Cos(i * 2.4f)) * (.12f * (i % 7));
                from = Ground(from.x, from.z);
                Walker.Put(from, i * 47f, 0f, false);
                yield return Wait(.3f);
                string name = "from the fire " + i;
                if (i >= 12 && cards.Count > 0)
                {
                    UpgradeCard card = cards[0];
                    cards.RemoveAt(0);
                    if (card.Behind != null) Play.State.Known.Add(card.Behind);
                    AutoRules.Supply(Play.State, card.Needs, true);
                    if (Play.State.Build(Play.Me, card)) Play.Tell("built", card.Id);
                    name += ", " + card.Id + " just built";
                    yield return Wait(4f);
                }
                carried = null;
                float began = Now;
                yield return GoTo(room, 1f, 18f, "the room");
                Report.Steps.Add(new AutoReport.Step
                {
                    Name = name, Ok = carried == null, Seconds = Now - began,
                    Note = $"looked {tries} times for {looked:F1} s, held {held:F1} s"
                });
                if (carried != null) yield return Picture("held-up");
                AutoRun.Save(false);
            }
        }
    }
}
