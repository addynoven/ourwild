#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The leader dies (<c>-trial lead</c>, started by tools/pair.sh): Ana shares and is killed, Ben plays on and leads,
    /// Ana comes back (<c>-turn 2</c>), and at last once more alone (<c>-turn 3</c>). Ana is "host" at the table.
    /// </summary>
    internal sealed partial class AutoPlayer
    {
        /// <summary>A frame longer than this during the change of lead fails the trial, in seconds.</summary>
        private const float LongestAllowed = .05f;

        private IEnumerator LeaderDies(bool ana)
        {
            string turn = Word("-turn") ?? "1";
            if (!ana)
            {
                yield return Step("into the valley", 120f, Enter());
                if (Valley.Phase != ValleyPhase.Playing) yield break;
                yield return Step("Ben gathers", 40f, Gathers("berry_red", "berr"));
                yield return Step("Ana dies, Ben leads", 90f, TakesOver());
                yield return Step("Ben makes things", 30f, Makes());
                yield return Step("Ana is back", 150f, SeesAnaBack());
                yield return Step("Ben leaves", 30f, BenLeaves());
            }
            else if (turn == "1")
            {
                yield return Step("shares", 90f, Open());
                if (Valley.Phase != ValleyPhase.Playing) yield break;
                // What her own file is now it must be to the end: the script compares.
                File.Copy(AutoRun.SavePath, Path.Combine(table, "shared.wild"), true);
                yield return Step("Ana gathers and builds", 120f, AnaBefore());
                // Nothing more: the script kills this game here.
                while (true) yield return null;
            }
            else if (turn == "2")
            {
                yield return Step("back by the list", 90f, ByList());
                if (Valley.Phase != ValleyPhase.Playing) yield break;
                yield return Step("has all of it", 40f, HasAll());
                yield return Step("leads alone and leaves", 90f, LeadsAndLeaves());
            }
            else
            {
                yield return Step("back alone", 90f, ByList());
                if (Valley.Phase != ValleyPhase.Playing) yield break;
                yield return Step("all is still there", 30f, StillThere());
            }
        }

        private IEnumerator Gathers(string item, string word)
        {
            yield return Attempt(Collect(item, 2, word), 30f);
            if (!lastOk) Report.Note("gathering " + item + ": " + why);
            studio.Drive = default;
            searching = false;
        }

        private static bool Builds(string id)
        {
            UpgradeCard card = Book.Card(id);
            if (card.Behind != null) Play.State.Known.Add(card.Behind);
            AutoRules.Supply(Play.State, card.Needs, true);
            if (!Play.State.Build(Play.Me, card)) return false;
            Play.Tell("built", card.Id);
            return true;
        }

        private IEnumerator AnaBefore()
        {
            yield return Gathers("stick", "stick");
            if (!Builds("kitchen_1")) yield return new Trial.Failed("Ana could not build the kitchen");
            // Said to Ben, and saved.
            yield return Wait(4f);
            Leave("bag", Play.Me.Bag.Count("stick").ToString());
            while (Left("ready") == null) yield return null;
            Leave("pid", System.Diagnostics.Process.GetCurrentProcess().Id.ToString());
            Leave("kill", "now");
        }

        private IEnumerator TakesOver()
        {
            yield return Wait(3f);
            // On a hot PC the guard stops Ana's game for seconds: then Ben rightly leads by now. He goes and comes
            // again, which gives Ana the lead back.
            for (int i = 0; i < 4 && Valley.Session.IsHost; i++)
            {
                Report.Note("Ben led already (Ana's game was stopped for a while); he goes and comes again");
                Valley.Leave();
                yield return Wait(4f);
                yield return ByList("Ben");
                yield return Wait(1f);
            }
            if (Valley.Session.IsHost) yield return new Trial.Failed("Ben leads already");
            var frames = new List<(float at, float took)>();
            Leave("ready", "watching");
            float word = Time.realtimeSinceStartup, limit = Now + 60f;
            while (!Valley.Session.IsHost)
            {
                word = Time.realtimeSinceStartup - Valley.Session.Unheard;
                yield return null;
                frames.Add((Time.realtimeSinceStartup, Time.unscaledDeltaTime));
                if (Now > limit) yield return new Trial.Failed("never led");
            }
            float led = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup < word + 5f)
            {
                yield return null;
                frames.Add((Time.realtimeSinceStartup, Time.unscaledDeltaTime));
            }
            float longest = frames.Where(f => f.at >= word && f.at <= word + 5f).Max(f => f.took);
            Report.Note($"from Ana's last word to the lead: {led - word:F2} s; longest frame in those 5 seconds: {longest * 1000f:F0} ms");
            if (longest > LongestAllowed) yield return new Trial.Failed($"a frame of {longest * 1000f:F0} ms");
        }

        private IEnumerator Makes()
        {
            if (!Builds("reading_1")) yield return new Trial.Failed("Ben could not build a card");
            CraftData craft = Play.Get<Craft>()?.Data;
            if (craft == null) yield return new Trial.Failed("no beds and fires");
            craft.BedAt("yard_1").Sow(Garden.Outside[0]);
            string fire = craft.Fires.Keys.OrderBy(k => k, StringComparer.Ordinal).FirstOrDefault() ?? "trial";
            craft.FireAt(fire).Feed();
            yield return Wait(2f);
            Leave("made", "made");
        }

        private IEnumerator SeesAnaBack()
        {
            while (Valley.Session.HereCount < 2) yield return null;
            yield return Agree("back");
        }

        private IEnumerator BenLeaves()
        {
            yield return Meet("checked");
            Valley.Leave();
            yield return Wait(4f);
            Leave("gone", "gone");
        }

        private IEnumerator ByList(string name = "Ana")
        {
            if (Valley.All.Count == 0) yield return new Trial.Failed("no valley in the list");
            float began = Now;
            Valley.Enter(studio, AutoRun.Kit, Valley.All[0].Code, name);
            while (Valley.Phase == ValleyPhase.Entering || Valley.Phase == ValleyPhase.Loading) yield return null;
            if (Valley.Phase != ValleyPhase.Playing) yield return new Trial.Failed("not let in: " + Valley.Why);
            while (studio.Moving || Play == null) yield return null;
            yield return Wait(2f);
            Report.Note($"came back in {Now - began:F1} s; away {Valley.Away} s");
        }

        private static string Missing()
        {
            var gone = new List<string>();
            if (!Play.State.Built.Contains("kitchen_1")) gone.Add("her kitchen");
            if (Play.Get<Craft>()?.Data.BedAt("yard_1").Empty ?? true) gone.Add("Ben's sowing");
            return string.Join(", ", gone);
        }

        private IEnumerator HasAll()
        {
            yield return Agree("back");
            if (Missing().Length > 0) yield return new Trial.Failed("missing: " + Missing());
            int had = int.Parse(Own("bag"));
            if (Play.Me.Bag.Count("stick") < had) yield return new Trial.Failed($"her bag had {had} sticks, has {Play.Me.Bag.Count("stick")}");
            yield return Meet("checked");
        }

        /// <summary>What this role said, also in an earlier run of it.</summary>
        private string Own(string name) => File.ReadAllText(Path.Combine(table, role + "-" + name));

        /// <summary>What must still be there after nobody has played for a while: fires burn down and days go by.</summary>
        private static string Lasting() =>
            string.Join("\n", Print().Split('\n').Where(l => l.StartsWith("store ") || l.StartsWith("built ") || l.StartsWith("known ") || l.StartsWith("bed ") || l.StartsWith("room ")));

        private IEnumerator LeadsAndLeaves()
        {
            while (Left("gone") == null || !Valley.Session.IsHost || Valley.Session.HereCount != 1) yield return null;
            Play.State.Store.Add("stone", 2);
            yield return Wait(2f);
            Leave("final", Lasting());
            Leave("bag", Play.Me.Bag.Count("stick").ToString());
            Valley.Leave();
            yield return Wait(4f);
        }

        private IEnumerator StillThere()
        {
            if (!Valley.Session.IsHost || Valley.Session.HereCount != 1) yield return new Trial.Failed("not alone");
            if (Valley.Away <= 0) yield return new Trial.Failed("away was not told");
            string[] then = Own("final").Split('\n'), now = Lasting().Split('\n');
            string[] gone = then.Except(now).ToArray();
            if (gone.Length > 0) yield return new Trial.Failed("gone: " + string.Join("; ", gone.Take(8)));
            int had = int.Parse(Own("bag"));
            if (Play.Me.Bag.Count("stick") < had) yield return new Trial.Failed("her sticks are gone");
            Valley.Leave();
            yield return Wait(3f);
        }
    }
}
#endif
