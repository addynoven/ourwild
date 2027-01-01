using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wildbrush.Adventure.Play
{
    /// <summary>The small sums of the game that plays itself. Plain, no engine calls.</summary>
    public static class AutoRules
    {
        /// <summary>What differs between a saved adventure and the loaded one. Empty: the same.</summary>
        public static List<string> Differences(AdventureState was, AdventureState now)
        {
            var all = new List<string>();
            void Same(string what, object a, object b)
            {
                if (!Equals(a, b)) all.Add($"{what}: {a} before, {b} after");
            }
            Same("code", was.Code, now.Code);
            Same("day", was.Day, now.Day);
            Same("players", was.Players.Count, now.Players.Count);
            for (int i = 0; i < Math.Min(was.Players.Count, now.Players.Count); i++) Same($"bag of player {i + 1}", Things(was.Players[i].Bag), Things(now.Players[i].Bag));
            Same("store", Things(was.Store), Things(now.Store));
            Same("built", Words(was.Built), Words(now.Built));
            Same("known", Words(was.Known), Words(now.Known));
            var found = new List<string>();
            var after = new List<string>();
            foreach (Entry e in was.Found) found.Add($"{e.Id} {e.Day} {e.Count}");
            foreach (Entry e in now.Found) after.Add($"{e.Id} {e.Day} {e.Count}");
            Same("sketchbook", Words(found), Words(after));
            foreach (KeyValuePair<string, double> pair in was.Numbers) Same("number " + pair.Key, pair.Value, now.Number(pair.Key));
            return all;
        }

        private static string Things(Bag bag)
        {
            var all = new List<string>();
            foreach (ItemInfo item in Items.All)
                if (bag.Count(item.Id) > 0)
                    all.Add($"{item.Id} {bag.Count(item.Id)}");
            return Words(all);
        }

        private static string Words(IEnumerable<string> all)
        {
            var sorted = new List<string>(all);
            sorted.Sort(StringComparer.Ordinal);
            return string.Join(", ", sorted);
        }

        /// <summary>
        /// Put into the store what one still lacks for these needs, shared or not. Returns what was put, so
        /// that the report can say so.
        /// </summary>
        public static List<string> Supply(AdventureState state, IEnumerable<Need> needs, bool shared)
        {
            var given = new List<string>();
            foreach (Need need in needs)
            {
                int lacking = (shared ? state.Cost(need) : need.Count) - state.Have(state.Me, need.Item);
                if (lacking <= 0) continue;
                if (state.Store.Room(need.Item) < lacking) state.Store.Places++;
                state.Store.Add(need.Item, lacking);
                given.Add($"{lacking} {need.Item}");
            }
            return given;
        }

        /// <summary>Mouse movement that turns the walker from one look to another, at most so many degrees.</summary>
        public static Vector2 Turn(float yaw, float pitch, float wantYaw, float wantPitch, float most)
        {
            float across = ((wantYaw - yaw) % 360f + 540f) % 360f - 180f;
            float up = Math.Max(-80f, Math.Min(80f, wantPitch)) - pitch;
            // Explorer.Step: yaw goes .12 degrees per unit across, pitch .10 against the unit up.
            return new Vector2(Math.Max(-most, Math.Min(most, across)) / .12f, -Math.Max(-most, Math.Min(most, up)) / .10f);
        }

        /// <summary>
        /// Where one sees most of a cave, in the plan's metres: a place with a step of room all round, between
        /// <paramref name="from"/> and <paramref name="to"/> metres into the hill, the look with the longest free view
        /// and glows in it, and the point it ends at. False: nowhere to stand.
        /// </summary>
        public static bool Outlook(CavePlan cave, float from, float to, out Vector3 feet, out Vector3 end)
        {
            const float Eye = 1.65f, Most = 16f, Room = 1f;
            feet = end = default;
            float best = 0f;
            // The free way of a look, in half metres, and where it ends: rock before, over or under the eye.
            float Free(float x, float z, float y, float dx, float dz, float most)
            {
                float far = 0f;
                while (far < most)
                {
                    float floor = cave.FloorAt(x + dx * (far + .5f), z + dz * (far + .5f)), roof = cave.CeilingAt(x + dx * (far + .5f), z + dz * (far + .5f));
                    if (float.IsNaN(floor) || floor > y - .3f || roof < y + .15f) break;
                    far += .5f;
                }
                return far;
            }
            for (int iz = 0; iz < cave.Nz; iz += 2)
            for (int ix = 0; ix < cave.Nx; ix += 2)
            {
                float x = cave.X0 + ix * cave.Step, z = cave.Z0 + iz * cave.Step, floor = cave.FloorAt(x, z);
                if (-z < from || -z > to || float.IsNaN(floor) || cave.CeilingAt(x, z) < floor + 2f) continue;
                if (cave.HasWater && floor < cave.WaterY + .1f) continue;
                float y = floor + Eye;
                bool open = true;
                for (int i = 0; i < 8 && open; i++) open = Free(x, z, y, (float)Math.Sin(i * Math.PI / 4), (float)Math.Cos(i * Math.PI / 4), Room) >= Room;
                if (!open) continue;
                for (int i = 0; i < 24; i++)
                {
                    float dx = (float)Math.Sin(i * Math.PI / 12), dz = (float)Math.Cos(i * Math.PI / 12), far = Free(x, z, y, dx, dz, Most), worth = far;
                    foreach (CaveGlow glow in cave.Glows)
                    {
                        float gx = glow.At.x - x, gz = glow.At.z - z, away = (float)Math.Sqrt(gx * gx + gz * gz);
                        // In the picture, not before the nose, and nothing between.
                        if (away < 3f || away > Most || (gx * dx + gz * dz) / away < .87f) continue;
                        if (Free(x, z, y, gx / away, gz / away, away) >= away - 1.5f) worth += 5f;
                    }
                    if (worth <= best) continue;
                    best = worth;
                    feet = new Vector3(x, floor, z);
                    end = new Vector3(x + dx * far, 0f, z + dz * far);
                    end.y = (cave.FloorNear(end.x, end.z, 2f) + Math.Min(cave.CeilingNear(end.x, end.z, 2f), cave.FloorNear(end.x, end.z, 2f) + 3f)) * .5f;
                }
            }
            return best > 0f && !float.IsNaN(end.y);
        }

        /// <summary>Where to look from an eye to see a point: yaw, and pitch with down positive.</summary>
        public static void LookAt(Vector3 eye, Vector3 at, out float yaw, out float pitch)
        {
            float x = at.x - eye.x, y = at.y - eye.y, z = at.z - eye.z;
            yaw = (float)(Math.Atan2(x, z) * 180.0 / Math.PI);
            pitch = (float)(-Math.Atan2(y, Math.Sqrt(x * x + z * z)) * 180.0 / Math.PI);
        }

        /// <summary>
        /// A way over the land from one spot to another in squares of <paramref name="cell"/> metres, round lakes and
        /// cliffs. <paramref name="toil"/> says what a metre costs at a spot, at least 1; infinity cannot be walked. When the
        /// goal cannot be reached the way leads as near to it as it gets. Without the start; never empty.
        /// </summary>
        public static List<Vector2> Route(Vector2 from, Vector2 to, Func<float, float, float> toil, float cell = 3f, int most = 60000)
        {
            var gone = new Dictionary<(int, int), (float far, (int, int) before)> { { (0, 0), (0f, (0, 0)) } };
            var shut = new HashSet<(int, int)>();
            var open = new SortedSet<(float, int, int)>();
            float Left((int, int) c)
            {
                float x = from.x + c.Item1 * cell - to.x, y = from.y + c.Item2 * cell - to.y;
                return (float)Math.Sqrt(x * x + y * y);
            }
            (int, int) best = (0, 0);
            open.Add((Left(best), 0, 0));
            while (open.Count > 0 && shut.Count < most)
            {
                (float, int, int) first = open.Min;
                open.Remove(first);
                (int, int) at = (first.Item2, first.Item3);
                if (!shut.Add(at)) continue;
                if (Left(at) < Left(best)) best = at;
                if (Left(at) <= cell) break;
                for (int i = -1; i <= 1; i++)
                    for (int j = -1; j <= 1; j++)
                    {
                        (int, int) next = (at.Item1 + i, at.Item2 + j);
                        if (i == 0 && j == 0 || shut.Contains(next)) continue;
                        float each = toil(from.x + next.Item1 * cell, from.y + next.Item2 * cell);
                        if (float.IsPositiveInfinity(each)) continue;
                        float far = gone[at].far + each * cell * (i != 0 && j != 0 ? 1.41421f : 1f);
                        if (gone.TryGetValue(next, out (float far, (int, int) before) known) && known.far <= far) continue;
                        gone[next] = (far, at);
                        open.Add((far + Left(next), next.Item1, next.Item2));
                    }
            }
            var way = new List<Vector2>();
            for ((int, int) at = best; at != (0, 0); at = gone[at].before) way.Add(new Vector2(from.x + at.Item1 * cell, from.y + at.Item2 * cell));
            way.Reverse();
            if (way.Count == 0 || Left(best) <= cell) way.Add(to);
            return way;
        }

        /// <summary>
        /// The nearest bank one gets to on foot: dry, with deep water a cast in front of it (<paramref name="over"/>).
        /// Not from the lake's middle outwards: the first dry spot there may be an islet, and whoever is set down
        /// on it does not get home again.
        /// </summary>
        public static bool Shore(Vector2 from, float water, Func<float, float, float> height, Func<float, float, float> toil, out Vector2 bank, out Vector2 over, float cell = 2f, int most = 30000)
        {
            bank = over = from;
            var seen = new HashSet<(int, int)> { (0, 0) };
            var next = new Queue<(int x, int z)>();
            next.Enqueue((0, 0));
            while (next.Count > 0 && seen.Count < most)
            {
                (int x, int z) = next.Dequeue();
                bank = new Vector2(from.x + x * cell, from.y + z * cell);
                // Not at the house itself: its deck hangs over the water.
                if ((x * x + z * z) * cell * cell > 14f * 14f && height(bank.x, bank.y) > water + .02f)
                    for (int i = 0; i < 12; i++)
                    {
                        double a = i * Math.PI / 6;
                        over = bank + new Vector2((float)Math.Sin(a), (float)Math.Cos(a)) * 9f;
                        Vector2 half = (bank + over) * .5f;
                        if (height(over.x, over.y) < water - .7f && height(half.x, half.y) < water - .4f) return true;
                    }
                foreach ((int dx, int dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    if (seen.Add((x + dx, z + dz)) && !float.IsPositiveInfinity(toil(from.x + (x + dx) * cell, from.y + (z + dz) * cell)))
                        next.Enqueue((x + dx, z + dz));
            }
            return false;
        }

        public static float Length(IReadOnlyList<Vector2> way)
        {
            float all = 0f;
            for (int i = 1; i < way.Count; i++) all += (float)Math.Sqrt((way[i].x - way[i - 1].x) * (way[i].x - way[i - 1].x) + (way[i].y - way[i - 1].y) * (way[i].y - way[i - 1].y));
            return all;
        }

        /// <summary>So far along a line through these points; holds at the end.</summary>
        public static Vector2 Along(IReadOnlyList<Vector2> way, float metres, out float yaw)
        {
            yaw = 0f;
            for (int i = 1; i < way.Count; i++)
            {
                Vector2 step = way[i] - way[i - 1];
                float length = (float)Math.Sqrt(step.x * step.x + step.y * step.y);
                yaw = (float)(Math.Atan2(step.x, step.y) * 180.0 / Math.PI);
                if (metres <= length || i == way.Count - 1) return way[i - 1] + step * Math.Min(1f, metres / Math.Max(.001f, length));
                metres -= length;
            }
            return way.Count > 0 ? way[0] : Vector2.zero;
        }
    }
}
