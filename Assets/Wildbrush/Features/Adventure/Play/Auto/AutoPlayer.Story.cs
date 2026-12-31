using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The way of <c>-storyrun</c>: "The five lights" from the first ring of the radio to Ida at the door, each deed by
    /// the E key where it is offered (only the ways between are jumped), then the 4x4: mended, and driven for minutes.
    /// </summary>
    internal sealed partial class AutoPlayer
    {
        private Lights Radio => Play.Get<Lights>();

        private static bool Known(int chapter, string what) => Play.State.Known.Contains($"lights_{chapter}_{what}");

        private IEnumerator StoryRun()
        {
            Report.Note("land " + BigMaker.LandOf(World.Seed));
            for (int n = 1; n <= 5; n++)
            {
                yield return Step($"chapter {n} answer the radio", 60f, Answer(n));
                if (!Known(n, "answered")) yield break;
                yield return Step($"chapter {n} find the place", 60f, Arrive(n));
                yield return Step($"chapter {n} light the lamp", 150f, Work(n));
                if (!Known(n, "lit")) yield break;
            }
            yield return Step("Ida at the door", 20f, SeeIda());
            yield return Step("mend the 4x4", 60f, MendCar());
            yield return Step("drive the 4x4", 130f, DriveCar());
        }

        private IEnumerator Answer(int n)
        {
            // The next evening's call comes with the next day, by the dawn of the game itself.
            if (n == 1) Play.State.Played = Mathf.Max((float)Play.State.Played, 200f);
            else
            {
                int day = Play.State.Day;
                Hour(4.97f);
                World.Stopped = false;
                while (Play.State.Day == day) yield return null;
            }
            Hour(9f);
            ICabin cabin = Play.Get<ICabin>();
            Vector3 table = cabin.Out(new Vector3(-1.25f, 1.08f, 1.4f));
            yield return Reach(table, "answer the radio");
            if (!used) yield return new Trial.Failed("the radio was never offered; E said: " + Hint);
            while (!Known(n, "answered")) yield return null;
        }

        private IEnumerator Arrive(int n)
        {
            Hour(n == 4 ? 7f : n == 5 ? 21f : 11f);
            if (n == 5)
            {
                while (!Known(5, "storm")) yield return null;
                yield break;
            }
            Vector3 at = Radio.LampOf(n);
            for (int i = 0; i < 12 && !Known(n, "there"); i++)
            {
                float a = i * 30f * Mathf.Deg2Rad;
                Vector3 spot = Ground(at.x + Mathf.Sin(a) * 11f, at.z + Mathf.Cos(a) * 11f);
                Walker.Put(spot, i * 30f + 180f, 0f, false);
                yield return Wait(1f);
            }
            // A cave's lamp lies deep: the mouth is what one finds.
            if (!Known(n, "there"))
            {
                Vector3 mouth = Radio.NextOf(n);
                Walker.Put(Ground(mouth.x, mouth.z), 0f, 0f, false);
                yield return Wait(1f);
            }
            if (!Known(n, "there")) yield return new Trial.Failed("stood by it and it was not found");
        }

        private IEnumerator Work(int n)
        {
            for (int deed = 0; deed < 9 && !Known(n, "lit"); deed++)
            {
                if (n == 3) Play.Get<IHands>()?.Hold(Tools.Lantern);
                if (n == 5 && Known(5, "held")) Hour(9f);
                else if (n == 5) Hour(22f);
                int known = Play.State.Known.Count;
                string held = Play.Get<IHands>()?.Held;
                Vector3 at = Radio.NextOf(n);
                string wanted = deed + ": ";
                yield return Reach(at, "oil", "lens", "lamp", "chain", "rope", "mirror", "lantern", "bell", "wick");
                if (!used) yield return new Trial.Failed($"deed {deed} never offered at {at}, the walker at {Walker.Position}, rowing {Walker.Rowing}; E says: {Hint}");
                Report.Note($"chapter {n}, {wanted}{pressed}" + (Walker.Rowing > 0 ? " (from the boat)" : ""));
                float until = Now + 6f;
                while (Now < until && Play.State.Known.Count == known && Play.Get<IHands>()?.Held == held) yield return null;
                if (Now >= until) yield return new Trial.Failed("pressed, and nothing came of it: " + pressed);
                yield return Picture($"chapter {n} deed {deed}", true);
                yield return Wait(.6f);
            }
            if (!Known(n, "lit")) yield return new Trial.Failed("the lamp is still dark");
        }

        /// <summary>To where this can be done, in a boat if there is water under it, and E.</summary>
        private IEnumerator Reach(Vector3 at, params string[] words)
        {
            used = false;
            if (World.Height(at.x, at.z) < Water - 1f && at.y > Water - .5f)
            {
                yield return Alongside(at);
                if (Walker.Rowing > 0) yield return Use(at, words);
                if (used) yield break;
            }
            foreach (float far in new[] { 1.3f, 1.9f, .8f })
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f;
                    Walker.Put(new Vector3(at.x + Mathf.Sin(a) * far, at.y - 1.1f, at.z + Mathf.Cos(a) * far), i * 45f + 180f, 10f, false);
                    yield return Wait(.35f);
                    // Fallen through or out of it: not a place to stand.
                    if (Mathf.Abs(Walker.Position.y - at.y) > 2.4f) continue;
                    yield return FaceAt(at);
                    yield return Wait(.15f);
                    if (!Says(words)) continue;
                    pressed = Hint;
                    yield return Tap(Key.E);
                    used = true;
                    yield break;
                }
        }

        /// <summary>The first boat of the map, brought beside this and got into.</summary>
        private IEnumerator Alongside(Vector3 at)
        {
            int boat = World.Things.FindIndex(t => t.Kind == ThingKind.Boat);
            if (boat < 0)
            {
                Report.Note("no boat on this map");
                yield break;
            }
            Thing thing = World.Things[boat];
            thing.X = at.x + 2.4f;
            thing.Z = at.z;
            World.Things[boat] = thing;
            Walker.Put(new Vector3(thing.X, Water, thing.Z), 270f, 0f, false);
            Walker.Board(boat + 1);
            yield return Wait(.8f);
        }

        private IEnumerator SeeIda()
        {
            Vector3 door = Play.Get<ICabin>().Out(new Vector3(-.3f, .62f, 4.5f)), before = Play.Get<ICabin>().Out(new Vector3(.6f, .62f, 8.5f));
            Hour(9f);
            Walker.Put(Ground(before.x, before.z), 0f, 0f, false);
            yield return Wait(1f);
            yield return FaceAt(door + Vector3.up * 1.3f);
            yield return Wait(2f);
        }

        private IEnumerator MendCar()
        {
            CarPart car = Play.Get<CarPart>();
            float until = Now + 15f;
            while (Now < until && !car.Stands(out _, out _)) yield return null;
            if (!car.Stands(out Vector3 at, out float yaw)) yield return new Trial.Failed("no 4x4 on this map");
            foreach (Need need in new List<Need> { new Need("resin", 3), new Need("rope", 2), new Need("lamp_oil", 1), new Need("plank", 2) })
                Play.Me.Bag.Add(need.Item, need.Count);
            for (int i = 0; i < 3; i++)
            {
                yield return ToCar(at, yaw, "patch", "oil", "mend");
                if (!used) yield return new Trial.Failed("repair " + i + " not offered; E says: " + Hint);
                Report.Note("4x4: " + pressed);
                yield return Wait(1f);
            }
            if (Play.State.Number("car.mended") < 3) yield return new Trial.Failed("mended only " + Play.State.Number("car.mended"));
        }

        private IEnumerator ToCar(Vector3 at, float yaw, params string[] words)
        {
            used = false;
            foreach (float side in new[] { 90f, 270f })
            {
                float a = (yaw + side) * Mathf.Deg2Rad;
                Walker.Put(Ground(at.x + Mathf.Sin(a) * 2f, at.z + Mathf.Cos(a) * 2f), yaw + side + 180f, 10f, false);
                yield return Wait(.5f);
                yield return Use(at + Vector3.up, words);
                if (used) yield break;
            }
        }

        /// <summary>Two minutes at the wheel by the keys: ahead, and round where something is in the way.</summary>
        private IEnumerator DriveCar()
        {
            CarPart car = Play.Get<CarPart>();
            car.Stands(out Vector3 at, out float yaw);
            Hour(10f);
            yield return ToCar(at, yaw, "drive");
            if (!used || !car.Aboard) yield return new Trial.Failed("not at the wheel; E says: " + Hint);
            float driven = 0f, fastest = 0f, stood = 0f, back = 0f, picture = Now + 6f, until = Now + 100f, longest = 0f;
            int freed = 0, side = 1;
            Vector3 last = at;
            while (Now < until)
            {
                var held = new List<Key>();
                if (back > 0f) { held.Add(Key.S); held.Add(side > 0 ? Key.A : Key.D); back -= Time.deltaTime; }
                else
                {
                    held.Add(Key.W);
                    if (Mathf.Sin(Now * .35f) > .75f) held.Add(Key.D);
                    else if (Mathf.Sin(Now * .35f) < -.75f) held.Add(Key.A);
                }
                InputSystem.QueueStateEvent(keys, new KeyboardState(held.ToArray()));
                yield return null;
                car.Stands(out Vector3 now, out _);
                float gone = new Vector2(now.x - last.x, now.z - last.z).magnitude;
                last = now;
                driven += gone;
                fastest = Mathf.Max(fastest, gone / Mathf.Max(Time.deltaTime, .001f));
                stood = gone < .002f ? stood + Time.deltaTime : 0f;
                longest = Mathf.Max(longest, stood);
                if (stood > .7f && back <= 0f) { back = 1.8f; stood = 0f; side = -side; freed++; }
                if (Now < picture) continue;
                picture = Now + 24f;
                yield return Picture("driving", true);
            }
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return Wait(.5f);
            Report.Note($"4x4: drove {driven:F0} m in 100 s, stopped {freed} times by something in the way, longest stand {longest:F1} s");
            yield return Tap(Key.E);
            yield return Wait(.5f);
            if (car.Aboard) yield return new Trial.Failed("could not get out");
            if (driven < 150f) yield return new Trial.Failed($"only {driven:F0} m");
        }
    }
}
