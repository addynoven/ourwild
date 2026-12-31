using System;
using System.Collections.Generic;
using static Wildbrush.World.Field;

namespace Wildbrush.World
{
    public static partial class WorldMaker
    {
        private sealed partial class Plan
        {
            /// <summary>Within this of the middle everything important stands.</summary>
            private const int Inner = 145;

            private readonly List<(int x, int z, int yaw)> cabins = new List<(int x, int z, int yaw)>();
            private readonly List<(int x, int z)> hillRocks = new List<(int x, int z)>();
            private int homeX, homeZ, markX, markZ, startX, startZ;
            private bool lighthouse, marked;
            private int boatX = -1, boatZ, boatYaw;

            private bool Wet(int i) => sea[i] || water[i] >= 60;

            private int Rough(int x, int z)
            {
                int low = int.MaxValue, high = int.MinValue;
                for (int b = -6; b <= 6; b += 3)
                for (int a = -6; a <= 6; a += 3)
                {
                    int v = h[(z + b) * Field.N + x + a];
                    low = Math.Min(low, v);
                    high = Math.Max(high, v);
                }
                return high - low;
            }

            public IEnumerable<bool> Places()
            {
                var wet = new bool[Cells];
                for (int i = 0; i < Cells; i++) wet[i] = Wet(i);
                toWater = Distance(wet);
                yield return true;

                bool anySea = false;
                for (int i = 0; i < Cells && !anySea; i++)
                {
                    int x = i % Field.N, z = i / Field.N;
                    anySea = sea[i] && Far(Mid, Mid, x, z) < 165;
                }
                lighthouse = code.Lighthouse == Choice.Yes || code.Lighthouse == Choice.Auto && anySea;
                if (lighthouse) FindShore(anySea);
                SeaCliffs();
                yield return true;
                FindHome();
                yield return true;
                if (!lighthouse) RaiseHill();

                if (code.Cabin != CabinCount.None) AddCabin(homeX, homeZ);
                else Level(homeX, homeZ, 6, 14);
                if (code.Cabin == CabinCount.Few) Neighbours();

                // The start is a little way out in front of the door, looking at the landmark.
                int far = Math.Max(1, Far(homeX, homeZ, markX, markZ));
                // Well clear of the water: banks and shores wander a few metres from where they were drawn.
                bool Clear(int x, int z) => toWater[z * Field.N + x] >= 40 && toSea[z * Field.N + x] >= 80;
                bool found = false;
                for (int step = 10; step >= 6 && !found; step--)
                {
                    startX = homeX + (markX - homeX) * step / far;
                    startZ = homeZ + (markZ - homeZ) * step / far;
                    found = Clear(startX, startZ);
                }
                for (int out_ = 7; out_ <= 30 && !found; out_++)
                for (int turn = 0; turn < 16 && !found; turn++)
                {
                    Way(turn, out int wx, out int wz);
                    startX = homeX + wx * out_ / 1024;
                    startZ = homeZ + wz * out_ / 1024;
                    found = Clear(startX, startZ);
                }
                if (lighthouse) Level(markX, markZ, 5, 10);
                yield return true;
                OpenView();
                Moor();
                yield return true;
                Finds();
            }

            private readonly List<(SightKind kind, int x, int z)> finds = new List<(SightKind kind, int x, int z)>();

            private int TreeLine => kind == WorldKind.Mountains ? 17 * Metre : 24 * Metre;

            /// <summary>Deep enough all round for a boat to lie.</summary>
            private bool Deep(int x, int z)
            {
                // Sea cliffs stand out into the water, so a boat keeps farther from them.
                for (int b = -9; b <= 9; b += 3)
                for (int a = -9; a <= 9; a += 3)
                {
                    int i = (z + b) * Field.N + x + a;
                    if (cliff[i] > 0 || Math.Abs(a) <= 6 && Math.Abs(b) <= 6 && !sea[i] && water[i] < 250) return false;
                }
                return true;
            }

            /// <summary>One or two things worth coming across, well away from the start.</summary>
            private void Finds()
            {
                var choices = new List<SightKind> { SightKind.StoneRing };
                if (code.Cabin == CabinCount.Auto && code.Trees != Amount.None) choices.Add(SightKind.Hermit);
                if (code.Flowers != Amount.None) choices.Add(SightKind.Meadow);
                choices.Add(SightKind.Boat);
                int wanted = 1 + dice.Below(2);
                while (finds.Count < wanted && choices.Count > 0)
                {
                    var choice = choices[dice.Below(choices.Count)];
                    choices.Remove(choice);
                    Seek(choice);
                }
                // A small island has little room: then nearer the water, or in sight.
                if (finds.Count == 0) Seek(SightKind.StoneRing);
                if (finds.Count == 0) Seek(SightKind.StoneRing, true);
            }

            private void Seek(SightKind what, bool anywhere = false)
            {
                int best = int.MinValue, fx = 0, fz = 0;
                for (int z = 40; z < Field.N - 40; z += 4)
                for (int x = 40; x < Field.N - 40; x += 4)
                {
                    int i = z * Field.N + x, away = Far(x, z, startX, startZ);
                    if (away < 65 || Far(Mid, Mid, x, z) > (anywhere ? 165 : 148) || !anywhere && marked && Far(x, z, markX, markZ) < 30) continue;
                    bool taken = false;
                    foreach (var f in finds)
                        if (Far(x, z, f.x, f.z) < 50) taken = true;
                    if (taken) continue;
                    int score = Noise(x, z, 9, salt + 130 + (uint)what) / 8;
                    if (what == SightKind.Boat)
                    {
                        if (Far(x, z, homeX, homeZ) < 85 || !Deep(x, z)) continue;
                        bool shore = false;
                        for (int turn = 0; turn < 16 && !shore; turn++)
                        {
                            Way(turn, out int wx, out int wz);
                            int m = (z + wz * 15 / 1024) * Field.N + x + wx * 15 / 1024;
                            shore = mainland[m] && !Wet(m);
                        }
                        if (!shore) continue;
                        score += away * 4;
                    }
                    else
                    {
                        // On a small island the last resort is another island, a row away.
                        if (!mainland[i] && !(anywhere && boatX >= 0 && !Wet(i)) || cliff[i] > 0 || toWater[i] < (anywhere ? 40 : 90) || toSea[i] < (anywhere ? 90 : 180)) continue;
                        if (!anywhere && InView(x, z) > 0) continue;
                        int rough = Rough(x, z);
                        if (rough > 3 * Metre) continue;
                        score -= rough / 2;
                        if (what == SightKind.Hermit) score += Woodiness(x, z, TreeLine) + away;
                        else if (what == SightKind.Meadow) score += Hidden(x, z) ? 2000 : 0;
                        else score += away;
                    }
                    if (score <= best) continue;
                    best = score;
                    fx = x;
                    fz = z;
                }
                if (best == int.MinValue) return;
                finds.Add((what, fx, fz));
                if (what == SightKind.Hermit)
                {
                    Level(fx, fz, 6, 12);
                    cabins.Add((fx, fz, dice.Below(360)));
                }
                else if (what == SightKind.StoneRing) Level(fx, fz, 8, 15);
            }

            /// <summary>Is there ground between the start and this spot that hides it?</summary>
            private bool Hidden(int x, int z)
            {
                int far = Far(startX, startZ, x, z), eye = h[startZ * Field.N + startX] + Metre * 8 / 5, there = h[z * Field.N + x] + Metre;
                for (int s = 4; s < far - 8; s += 3)
                {
                    int i = (startZ + (z - startZ) * s / far) * Field.N + startX + (x - startX) * s / far;
                    if (h[i] > eye + (int)((long)(there - eye) * s / far) + Metre / 2) return true;
                }
                return false;
            }

            /// <summary>A point of land by the water, for the lighthouse: the more water around, the better.</summary>
            private void FindShore(bool anySea)
            {
                var aim = Spot(code.LighthousePlace, 110);
                int[] to = anySea ? toSea : toWater;
                int best = int.MinValue;
                markX = markZ = -1;
                for (int pass = 0; pass < 2 && best == int.MinValue; pass++)
                for (int z = 24; z < Field.N - 24; z += 3)
                for (int x = 24; x < Field.N - 24; x += 3)
                {
                    int i = z * Field.N + x, d = to[i];
                    if (Wet(i) || pass == 0 && (d < 70 || d > 120) || pass == 1 && d > 300) continue;
                    if (Far(Mid, Mid, x, z) > Inner) continue;
                    int round = 0;
                    for (int turn = 0; turn < 16; turn++)
                    {
                        Way(turn, out int wx, out int wz);
                        if (Wet((z + wz * 18 / 1024) * Field.N + x + wx * 18 / 1024)) round++;
                    }
                    int score = round * 12 + Noise(x, z, 9, salt + 61) / 200;
                    if (code.LighthousePlace != Place.Auto) score -= Far(x, z, aim.x, aim.z) * 3;
                    else score += Math.Min(90, Far(Mid, Mid, x, z));
                    if (score <= best) continue;
                    best = score;
                    markX = x;
                    markZ = z;
                }
                if (markX < 0) lighthouse = false;
                else marked = true;
            }

            /// <summary>A stretch of sea cliff, away from the lighthouse.</summary>
            private void SeaCliffs()
            {
                if (kind != WorldKind.Coast && kind != WorldKind.Island || code.Rocks == Amount.None || code.Hills == Hills.Flat) return;
                for (int t = 0; t < 500; t++)
                {
                    int x = Mid + dice.Between(-125, 125), z = Mid + dice.Between(-125, 125), i = z * Field.N + x;
                    if (sea[i] || toSea[i] > 80 || marked && Far(x, z, markX, markZ) < 80) continue;
                    var aim = Spot(code.CabinPlace, 80);
                    if (code.CabinPlace != Place.Auto && Far(x, z, aim.x, aim.z) < 70) continue;
                    int r = dice.Between(22, 34);
                    for (int b = -r; b <= r; b++)
                    for (int a = -r; a <= r; a++)
                    {
                        int c = (z + b) * Field.N + x + a;
                        int d = Far(x, z, x + a, z + b) + (Noise(x + a, z + b, 11, salt + 71) - 2048) / 300;
                        if (d >= r || sea[c] || toSea[c] > 110 || water[c] > 0 || toWater[c] == 0) continue;
                        cliff[c] = 255;
                    }
                    return;
                }
            }

            /// <summary>Flat ground with water to look at, and the landmark at a good distance.</summary>
            private void FindHome()
            {
                var aim = Spot(code.CabinPlace, 80);
                long best = long.MinValue;
                homeX = homeZ = Mid;
                for (int z = 40; z < Field.N - 40; z += 3)
                for (int x = 40; x < Field.N - 40; x += 3)
                {
                    int i = z * Field.N + x;
                    if (Wet(i) || !mainland[i] || cliff[i] > 0 || Far(Mid, Mid, x, z) > 130) continue;
                    int d = toWater[i] / 10;
                    long score = 0;
                    // Dry feet first of all.
                    if (d < 10) score -= (10 - d) * 400;
                    if (toSea[i] < 180) score -= (180 - toSea[i]) * 20;
                    score -= Math.Abs(d - 18) * (d > 45 ? 25 : 6);
                    score -= Rough(x, z) * 300 / Metre;
                    score -= h[i] * 12 / Metre;
                    if (lighthouse)
                    {
                        int far = Far(x, z, markX, markZ);
                        score -= far < 55 ? (55 - far) * 30 : far > 110 ? (far - 110) * 15 : 0;
                    }
                    for (int k = 8; k <= 16; k += 8)
                        if (cliff[i + k] + cliff[i - k] + cliff[i + k * Field.N] + cliff[i - k * Field.N] > 0) score -= 500;
                    if (code.CabinPlace != Place.Auto) score -= Far(x, z, aim.x, aim.z) * 25;
                    score += Noise(x, z, 21, salt + 81) / 40;
                    if (score <= best) continue;
                    best = score;
                    homeX = x;
                    homeZ = z;
                }
            }

            /// <summary>Without a lighthouse: a bare hilltop in the distance.</summary>
            private void RaiseHill()
            {
                var aim = Spot(code.HillPlace, 90);
                long best = long.MinValue;
                markX = Mid;
                markZ = Mid;
                for (int z = 50; z < Field.N - 50; z += 4)
                for (int x = 50; x < Field.N - 50; x += 4)
                {
                    int i = z * Field.N + x;
                    int far = Far(x, z, homeX, homeZ);
                    if (Wet(i) || toWater[i] < 200 || far < 65 || Far(Mid, Mid, x, z) > 135) continue;
                    long score = h[i] * 8 / Metre + Math.Min(toWater[i] / 10, 45) * 2 - Math.Abs(far - 105);
                    if (code.HillPlace != Place.Auto) score -= Far(x, z, aim.x, aim.z) * 4;
                    score += Noise(x, z, 19, salt + 91) / 100;
                    if (score <= best) continue;
                    best = score;
                    markX = x;
                    markZ = z;
                }
                marked = true;
                int home = h[homeZ * Field.N + homeX], here = h[markZ * Field.N + markX];
                int rise = (code.Hills == Hills.Flat ? 7 : 13) * Metre + dice.Below(4 * Metre);
                int tall = Math.Max(rise / 2, home + rise - here);
                int radius = Math.Min(48, Math.Max(24, tall * 3 / Metre));
                // Never over the water.
                radius = Math.Max(20, Math.Min(radius, toWater[markZ * Field.N + markX] / 10));
                Heap(markX, markZ, radius, tall);
                for (int k = 0; k < 4; k++)
                    hillRocks.Add((markX + dice.Between(-4, 4), markZ + dice.Between(-4, 4)));
            }

            /// <summary>Level ground, blending into what is round it. Water stays as it is.</summary>
            private void Level(int cx, int cz, int flat, int blend)
            {
                int to = h[cz * Field.N + cx];
                for (int z = cz - blend; z <= cz + blend; z++)
                for (int x = cx - blend; x <= cx + blend; x++)
                {
                    int i = z * Field.N + x;
                    int d = Far(cx, cz, x, z);
                    if (d > blend || sea[i]) continue;
                    int share = Smooth(blend, flat, d);
                    h[i] += (int)((long)(to - h[i]) * share >> 10);
                }
            }

            private void AddCabin(int x, int z)
            {
                Level(x, z, 7, 16);
                // The porch looks at the landmark.
                cabins.Add((x, z, marked ? Yaw(x - markX, z - markZ) : 0));
            }

            private void Neighbours()
            {
                for (int t = 0; t < 600 && cabins.Count < 3; t++)
                {
                    int x = homeX + dice.Between(-40, 40), z = homeZ + dice.Between(-40, 40), i = z * Field.N + x;
                    if (x < 30 || z < 30 || x >= Field.N - 30 || z >= Field.N - 30) continue;
                    if (Wet(i) || toWater[i] < 90 || toSea[i] < 180 || cliff[i] > 0 || Rough(x, z) > 2 * Metre) continue;
                    if (Far(x, z, markX, markZ) < 25 || Far(Mid, Mid, x, z) > Inner) continue;
                    bool near = false;
                    foreach (var c in cabins)
                        if (Far(x, z, c.x, c.z) < 18) near = true;
                    if (!near) AddCabin(x, z);
                }
            }

            /// <summary>Nothing stands between the start and the landmark: the ground in between is kept low.</summary>
            private void OpenView()
            {
                if (!marked) return;
                int length = Far(startX, startZ, markX, markZ);
                if (length < 20) return;
                int eye = h[startZ * Field.N + startX] + Metre * 8 / 5;
                int target = h[markZ * Field.N + markX] + (lighthouse ? 11 * Metre : 0);
                int stop = lighthouse ? length - 9 : length - 5;
                for (int s = 3; s < stop; s++)
                {
                    int cx = startX + (markX - startX) * s / length, cz = startZ + (markZ - startZ) * s / length;
                    // A hill is its own view: its near side is only shaved where it would hide the top.
                    int under = !lighthouse && s > length - 30 ? Metre * 2 / 5 : Metre * 3 / 2;
                    int cap = Math.Max(Metre / 3, eye + (int)((long)(target - eye) * s / length) - under);
                    int wide = 4 + 6 * s / length;
                    for (int z = cz - wide - 6; z <= cz + wide + 6; z++)
                    for (int x = cx - wide - 6; x <= cx + wide + 6; x++)
                    {
                        if (x < 1 || z < 1 || x >= Field.N - 1 || z >= Field.N - 1) continue;
                        int i = z * Field.N + x, d = Far(cx, cz, x, z);
                        if (d > wide + 6) continue;
                        int most = cap + Math.Max(0, d - wide) * Metre / 2;
                        if (h[i] > most) h[i] = most;
                        if (cliff[i] > 0) cliff[i] = 0;
                    }
                }
            }

            /// <summary>A rowing boat on the water nearest home.</summary>
            private void Moor()
            {
                int best = 90 * 90;
                for (int z = homeZ - 90; z <= homeZ + 90; z += 2)
                for (int x = homeX - 90; x <= homeX + 90; x += 2)
                {
                    if (x < 8 || z < 8 || x >= Field.N - 8 || z >= Field.N - 8 || Far(Mid, Mid, x, z) > 150) continue;
                    int d = (x - homeX) * (x - homeX) + (z - homeZ) * (z - homeZ);
                    if (d >= best) continue;
                    if (!Deep(x, z) || marked && Far(x, z, markX, markZ) < 14) continue;
                    best = d;
                    boatX = x;
                    boatZ = z;
                }
                // Side on to the shore one comes from.
                if (boatX >= 0) boatYaw = (Yaw(boatX - homeX, boatZ - homeZ) + 90) % 360;
            }
        }
    }
}
