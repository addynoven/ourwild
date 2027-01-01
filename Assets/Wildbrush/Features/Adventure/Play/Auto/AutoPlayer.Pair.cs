#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// Two real games in one valley (<c>-pair</c>, started by tools/pair.sh): <c>-role host|guest</c>, <c>-table</c> a
    /// folder both can write to, <c>-server</c> the address. They leave each other word there of what they have, and
    /// each compares the other's with its own.
    /// </summary>
    internal sealed partial class AutoPlayer
    {
        private string role, table, other;

        private IEnumerator Pair()
        {
            Application.targetFrameRate = 30; // two games on one computer
            role = Word("-role") ?? "host";
            other = role == "host" ? "guest" : "host";
            table = Word("-table") ?? AutoRun.Folder;
            string server = Word("-server") ?? TogetherPageRules.Home;
            bool host = role == "host";
            Together.Server = server;
            Together.PlayerPerson = host ? 2 : 3; // the two women; the men are in the leader trial
            if (Word("-trial") == "lead") Together.PlayerPerson = host ? 0 : 1;
            if (Word("-trial") == "lead")
            {
                yield return LeaderDies(host);
                yield break;
            }
            yield return Step("into one valley", 90f, host ? Open() : Enter());
            if (Valley.Phase != ValleyPhase.Playing) yield break;
            // On the way in one's own adventure was saved a last time. From here on nobody may touch it.
            byte[] own = File.Exists(AutoRun.SavePath) ? File.ReadAllBytes(AutoRun.SavePath) : null;
            yield return Step("the same valley", 30f, Agree("valley"));
            yield return Step("seeing each other", 40f, SeeEachOther());
            yield return Step("the guest builds a kitchen", 40f, Kitchen(host));
            yield return Step("both take the last log", 30f, LastLog());
            yield return Step("both sleep", 90f, BothSleep());
            Report.Note($"straight lines open: {Direct.Lines}; messages straight {Direct.SentStraight}, over the server {Direct.SentOverServer}");
            yield return Step("the guest leaves", 40f, Part(host, own));
        }

        private static string Word(string name)
        {
            string[] all = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(all, name);
            return at >= 0 && at + 1 < all.Length ? all[at + 1] : null;
        }

        /// <summary>Whole or not at all, so that the other never reads half of it.</summary>
        private void Leave(string name, string words)
        {
            string path = Path.Combine(table, role + "-" + name);
            File.WriteAllText(path + ".new", words);
            if (File.Exists(path)) File.Delete(path);
            File.Move(path + ".new", path);
        }

        private string Left(string name)
        {
            string path = Path.Combine(table, other + "-" + name);
            try { return File.Exists(path) ? File.ReadAllText(path) : null; }
            catch (IOException) { return null; }
        }

        private IEnumerator Meet(string name)
        {
            Leave("meet-" + name, "here");
            while (Left("meet-" + name) == null) yield return null;
        }

        private IEnumerator Open()
        {
            if (Play == null) yield return new Trial.Failed("there is no adventure to share");
            Valley.Share("Ana", "Pair");
            while (Valley.Phase == ValleyPhase.Sharing || Valley.Phase == ValleyPhase.Entering) yield return null;
            if (Valley.Phase != ValleyPhase.Playing) yield return new Trial.Failed("no valley: " + Valley.Why);
            Leave("code", Valley.Code);
            while (Valley.Session.HereCount < 2) yield return null;
            yield return Meet("valley-in");
        }

        private IEnumerator Enter()
        {
            string code;
            while ((code = Left("code")) == null) yield return null;
            AdventurePlay before = Play;
            float began = Now;
            Valley.Enter(studio, before.Kit, code.ToLowerInvariant(), "Ben");
            while (Valley.Phase == ValleyPhase.Entering || Valley.Phase == ValleyPhase.Loading) yield return null;
            if (Valley.Phase != ValleyPhase.Playing) yield return new Trial.Failed("not let in: " + Valley.Why);
            while (studio.Moving || Play == before) yield return null;
            Report.Note($"the valley came in {Now - began:F1} s; map {Play.State.Code}");
            foreach (string tool in new[] { "axe", "lantern", "mug" })
                if (Play.Me.Bag.Count(tool) == 0)
                    yield return new Trial.Failed("no " + tool + " in the new guest's bag");
            yield return Meet("valley-in");
        }

        /// <summary>All that is shared, as one text.</summary>
        private static string Print()
        {
            TogetherShared all = TogetherShared.Of(Play.State);
            var text = new StringBuilder();
            text.Append("map ").Append(Play.State.Code).Append(" day ").Append(Play.State.Day).Append(" players ").Append(Play.State.Players.Count).Append('\n');
            foreach (var one in all.Store.Where(s => s.Value > 0).OrderBy(s => s.Key, StringComparer.Ordinal)) text.Append("store ").Append(one.Key).Append(' ').Append(one.Value).Append('\n');
            foreach (string one in all.Built.OrderBy(s => s, StringComparer.Ordinal)) text.Append("built ").Append(one).Append('\n');
            foreach (string one in all.Known.OrderBy(s => s, StringComparer.Ordinal)) text.Append("known ").Append(one).Append('\n');
            foreach (var one in all.Found.OrderBy(s => s.Key, StringComparer.Ordinal)) text.Append("found ").Append(one.Key).Append(' ').Append(one.Value.count).Append('\n');
            foreach (var one in all.Numbers.OrderBy(s => s.Key, StringComparer.Ordinal)) text.Append("number ").Append(one.Key).Append(' ').Append(one.Value.ToString("F3", CultureInfo.InvariantCulture)).Append('\n');
            foreach (string room in CabinRooms.All) text.Append("room ").Append(room).Append(' ').Append(Play.Get<ICabin>()?.Step(room) ?? -1).Append('\n');
            CraftData craft = Play.Get<Craft>()?.Data;
            if (craft != null)
            {
                foreach (var bed in craft.Beds.Where(p => !p.Value.Empty).OrderBy(p => p.Key, StringComparer.Ordinal)) text.Append("bed ").Append(bed.Key).Append(' ').Append(bed.Value.Seed).Append('\n');
                foreach (var fire in craft.Fires.Where(p => p.Value.Burning).OrderBy(p => p.Key, StringComparer.Ordinal)) text.Append("fire ").Append(fire.Key).Append('\n');
            }
            return text.ToString();
        }

        /// <summary>Within ten seconds both must have the same of everything shared.</summary>
        private IEnumerator Agree(string name)
        {
            yield return Meet(name);
            string mine = null, theirs = null;
            float until = Now + 10f, since = -1f;
            while (Now < until)
            {
                mine = Print();
                Leave("has-" + name, mine);
                theirs = Left("has-" + name);
                // Alike for a while: the other must have the time to see it as well.
                if (mine != theirs) since = -1f;
                else if (since < 0f) since = Now;
                else if (Now - since > 1.5f)
                {
                    // Nobody goes on, and so changes something, before the other has seen it too.
                    yield return Meet("agreed-" + name);
                    yield break;
                }
                yield return Wait(.25f);
            }
            var here = new HashSet<string>((mine ?? "").Split('\n'));
            var there = new HashSet<string>((theirs ?? "").Split('\n'));
            yield return new Trial.Failed("not the same: only here " + string.Join("; ", here.Except(there).Take(8)) + " | only there " + string.Join("; ", there.Except(here).Take(8)));
        }

        private IEnumerator SeeEachOther()
        {
            // The guest walks a little way first; then both stand and say where.
            if (role == "guest") yield return Attempt(WalkTo(Ground(Walker.Position.x + 3f, Walker.Position.z + 2f), 1f), 12f);
            studio.Drive = default;
            searching = false;
            yield return Meet("stand");
            yield return Wait(2.5f);
            Vector3 at = Walker.Position;
            Leave("at", string.Join(" ", new[] { at.x, at.y, at.z }.Select(v => v.ToString("F2", CultureInfo.InvariantCulture))));
            string said;
            while ((said = Left("at")) == null) yield return null;
            float[] p = said.Split(' ').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray();
            var there = new Vector3(p[0], p[1], p[2]);
            if (Together.Friends.Count != 1) yield return new Trial.Failed(Together.Friends.Count + " friends instead of one");
            Friend friend = Together.Friends[0];
            float off = Vector3.Distance(there, new Vector3(friend.X, friend.Y, friend.Z));
            Report.Note($"{friend.Name} is seen {off:F2} m from where they stand, {Vector3.Distance(at, there):F1} m away");
            float aside = 180f;
            for (int i = 0; i < 4 && aside > 5f; i++)
            {
                yield return FaceAt(there + Vector3.up * 1.2f);
                yield return Wait(.3f);
                aside = Vector3.Angle(Play.Camera.transform.forward, there + Vector3.up * 1.2f - Play.Camera.transform.position);
            }
            Report.Note($"looks {aside:F0} degrees past them");
            yield return Picture("friend", true);
            if (!friend.Here || !friend.Seen || off > .3f) yield return new Trial.Failed("the friend is not where they stand");
            yield return Meet("seen");
        }

        private IEnumerator Kitchen(bool host)
        {
            UpgradeCard card = Book.Card("kitchen_1");
            if (host)
            {
                if (card.Behind != null) Play.State.Known.Add(card.Behind);
                AutoRules.Supply(Play.State, card.Needs, true);
            }
            yield return Agree("supplied");
            if (!host)
            {
                if (!Play.State.Build(Play.Me, card)) yield return new Trial.Failed("the guest could not build the card");
                Play.Tell("built", card.Id);
            }
            float until = Now + 12f;
            while (Now < until && (Play.Get<ICabin>()?.Step("kitchen") ?? 0) < 1) yield return null;
            if ((Play.Get<ICabin>()?.Step("kitchen") ?? 0) < 1) yield return new Trial.Failed("no kitchen here");
            yield return Wait(4f);
            if (Walker.Rooted) yield return new Trial.Failed("still held where they stand");
            yield return Agree("kitchen");
        }

        private IEnumerator LastLog()
        {
            if (role == "host")
            {
                Play.State.Store.Take("wood", Play.State.Store.Count("wood"));
                Play.State.Store.Add("wood", 1);
            }
            yield return Agree("one-log");
            yield return Meet("take");
            int got = Play.State.Store.Take("wood", 1);
            Play.Me.Bag.Add("wood", got);
            Report.Note(got + " log taken");
            if (got != 1) Report.Note("the other was quicker");
            yield return Agree("no-log");
            if (Play.State.Store.Count("wood") != 0) yield return new Trial.Failed("a log is left in the store");
        }

        private IEnumerator BothSleep()
        {
            int day = Play.State.Day;
            // The host lies down first and must wait for the guest.
            if (role == "guest") while (Left("lies") == null) yield return null;
            IReadOnlyList<StationAt> stations = Play.Get<ICabin>()?.Stations;
            StationAt bed = default;
            if (stations != null)
                foreach (StationAt one in stations)
                    if (one.Kind == "sleep") { bed = one; break; }
            if (bed.Kind == null) yield return new Trial.Failed("no bed");
            float a = bed.Yaw * Mathf.Deg2Rad;
            Walker.Put(bed.At, Walker.Yaw, 0f, false);
            yield return Wait(.5f);
            yield return Use(bed.At + new Vector3(Mathf.Sin(a) * .9f, .6f, Mathf.Cos(a) * .9f), "lie down", "sleep");
            if (!used) yield return new Trial.Failed("no bed was offered");
            yield return Wait(1.5f);
            if (role == "host")
            {
                yield return Tap(Key.E);
                yield return Wait(3f);
                if (studio.Asleep || Play.State.Day != day) yield return new Trial.Failed("slept without waiting for the guest");
                yield return Picture("waiting");
                Leave("lies", "in bed");
            }
            float until = Now + 45f;
            while (Now < until && Play.State.Day == day) yield return null;
            while (studio.Asleep) yield return null;
            yield return Wait(2f);
            studio.Drive = new Explore.Controls { Stick = Vector2.down };
            yield return Wait(.5f);
            studio.Drive = default;
            Report.Note($"day {day} became {Play.State.Day}, {Play.Hour:F2} o'clock");
            if (Play.State.Day != day + 1) yield return new Trial.Failed($"the day went from {day} to {Play.State.Day}");
            yield return Agree("morning");
        }

        private IEnumerator Part(bool host, byte[] own)
        {
            yield return Meet("part");
            if (!host)
            {
                Valley.Leave();
                yield return Wait(1f);
                byte[] now = own != null && File.Exists(AutoRun.SavePath) ? File.ReadAllBytes(AutoRun.SavePath) : null;
                Leave("gone", "gone");
                if (own != null && (now == null || !own.SequenceEqual(now))) yield return new Trial.Failed("the guest's own adventure was written over");
                yield break;
            }
            while (Left("gone") == null) yield return null;
            yield return Wait(2f);
            if (Valley.Session.HereCount != 1 || Together.Friends.Count != 0 || Play.State.Players.Count != 1) yield return new Trial.Failed("the guest is still counted");
            if (Play.State.Players.Count == 1 && Play.State.Built.Contains("kitchen_1")) Valley.Leave();
        }
    }
}
#endif
