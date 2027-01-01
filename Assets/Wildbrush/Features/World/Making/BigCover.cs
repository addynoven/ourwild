using System;
using System.Collections.Generic;
using Wildbrush.Core;
using static Wildbrush.World.Field;

namespace Wildbrush.World
{
    public static partial class BigMaker
    {
        /// <summary>Tall dark trees close together, ferns under them, hardly any grass.</summary>
        public static readonly BrushRecipe OldWood = new BrushRecipe
        {
            Id = "old-wood", Name = "Old wood", Maker = "Ourwild", Icon = "tree", Ground = GroundLook.Woods,
            Voice = NoteVoice.Chime, Step = 9, Volume = .17f, Woods = true,
            Attracts = Draws.Squirrel | Draws.Owl | Draws.Firefly,
            Grows = new[]
            {
                new Growth(GrowKind.Pine, .98f) { SizeMin = 15f, SizeMax = 24f }, new Growth(GrowKind.Bush, .06f),
                new Growth(GrowKind.Fern, .5f), new Growth(GrowKind.Grass, -.5f)
            }
        };

        /// <summary>Light birches as they stand near water, with grass and a few flowers between them.</summary>
        public static readonly BrushRecipe BirchWood = new BrushRecipe
        {
            Id = "birch-wood", Name = "Birch wood", Maker = "Ourwild", Icon = "tree", Ground = GroundLook.Meadow, Cover = .45f,
            Voice = NoteVoice.Chime, Step = 13, Volume = .15f, Woods = true,
            Attracts = Draws.Deer | Draws.Songbird | Draws.Squirrel,
            Grows = new[]
            {
                new Growth(GrowKind.Pine, .72f)
                {
                    Looks = new[] { Planting.PineLooks, Planting.PineLooks + 1 }, SizeMin = 8f, SizeMax = 15f
                },
                new Growth(GrowKind.Bush, .1f) { Gold = .3f }, new Growth(GrowKind.Fern, .16f),
                new Growth(GrowKind.Flower, .05f) { Clump = .3f }
            }
        };

        /// <summary>One sets out in the golden light, half an hour before the sun is down.</summary>
        public const float FirstHour = 17.5f;

        private sealed partial class Plan
        {
            /// <summary>Strengths of the brushes, 0 to 255, and of bare rock, 0 to 63.</summary>
            private readonly int[] woods = new int[Cells], old = new int[Cells], birch = new int[Cells], flowers = new int[Cells],
                stones = new int[Cells], rock = new int[Cells];

            /// <summary>How much a spot wants to be wood: in wide shapes, and ever more towards the mountains.</summary>
            private int Woodiness(int x, int z) =>
                (Drift(x, z, 150, salt + 102) * 5 + Drift(x, z, 52, salt + 106)) / 6 + (Smooth(330, 560, Far(x, z, Mid, Mid)) * 800 >> 10);

            public IEnumerable<int> Cover()
            {
                Turn();
                yield return 0;
                Ways();
                yield return 0;
                for (int z = 1, i; z < C - 1; z++)
                {
                    for (int x = 1; x < C - 1; x++)
                    {
                        i = z * C + x;
                        Grow(i, Middle(x), Middle(z));
                    }
                    if (z % 4 == 3) yield return z;
                }
                foreach (MapPlace p in spots) Around(p);
                Setting();
                yield return 0;
                foreach (int piece in View()) yield return piece;
            }

            private void Grow(int i, int x, int z)
            {
                int dry = shore[i];
                if (dry < 20) return;
                int slope = Slope(i), high = h[i], far = Far(x, z, Mid, Mid);
                int patch = Drift(x, z, 38, salt + 108);

                int bare = Math.Max(Smooth(165, 250, slope), Smooth(64 * M, 84 * M, high + (patch - 2048) * M / 160));
                rock[i] = patch > 1100 ? 58 * bare >> 10 : 26 * bare >> 10;
                int scatter = Smooth(3050, 3400, Fractal(x, z, 46, salt + 101)) * 170 >> 10;
                stones[i] = Math.Max(scatter * Smooth(20, 60, dry) >> 10, Smooth(120, 200, slope) * 190 >> 10);

                // Meadows lie along the lakes, clearings anywhere in the woods.
                int meadow = Smooth(440, 240, lake[i] + (Drift(x, z, 60, salt + 109) - 2048) / 12) * Smooth(1900, 2350, Drift(x, z, 118, salt + 104)) >> 10;
                int glade = Smooth(860, 640, (Drift(x, z, 92, salt + 103) * 5 + Drift(x, z, 30, salt + 107)) / 6);
                int bloom = Math.Max(meadow, glade * 7 / 10) * Smooth(110, 60, slope) >> 10;
                flowers[i] = bloom * 205 >> 10;

                // Windy coast and wet river land are open; islands are wooded.
                int open = kind == LandKind.Coast ? 260 : kind == LandKind.River ? 340 : kind == LandKind.Islands ? -90 : 0;
                int tree = Smooth(1180 + open, 1700 + open, Woodiness(x, z));
                if (kind == LandKind.River) flowers[i] = Math.Max(flowers[i], (Smooth(900, 300, lake[i]) * Smooth(1500, 2300, patch) >> 10) * 200 >> 10);
                if (kind == LandKind.Coast) flowers[i] = Math.Max(flowers[i], Smooth(700, 200, lake[i]) * 90 >> 10);
                if (kind == LandKind.Mountains) rock[i] = Math.Max(rock[i], (Smooth(14 * M, 34 * M, high) * Smooth(2200, 2900, patch) >> 10) * 50 >> 10);
                if (kind == LandKind.Mountains)
                {
                    // Under the walls: scree where it is steep, trees where it levels out.
                    int under = Math.Abs(Aside(x, z));
                    int foot = Smooth(80, 130, under) * Smooth(370, 300, under) >> 10;
                    stones[i] = Math.Max(stones[i], (foot * Smooth(70, 150, slope) >> 10) * 190 >> 10);
                    tree = Math.Max(tree, (foot * Smooth(160, 80, slope) >> 10) * Smooth(1500, 2200, patch) >> 10);
                }
                tree = tree * (1024 - Math.Max(meadow, glade)) >> 10;
                tree = tree * Smooth(35, 90, dry) >> 10;
                tree = tree * Smooth(235, 150, slope) >> 10;
                tree = tree * Smooth(72 * M, 48 * M, high + (patch - 2048) * M / 160) >> 10;
                if (tree < 40) return;
                int light = Smooth(760, 260, dry + (Drift(x, z, 70, salt + 110) - 2048) / 5);
                int aged = Smooth(300, 480, far + (Drift(x, z, 140, salt + 111) - 2048) / 14);
                int birches = tree * light >> 10, dark = (tree - birches) * aged >> 10;
                birch[i] = birches * 235 >> 10;
                old[i] = dark * 250 >> 10;
                woods[i] = (tree - birches - dark) * 225 >> 10;
            }

            /// <summary>What a place needs round it: open ground, or the very thing it is named for.</summary>
            private void Around(MapPlace p)
            {
                if (p.Type == PlaceType.Lake) return;
                int px = (int)p.X + Mid, pz = (int)p.Z + Mid, r = (int)p.Radius, reach = r + 26;
                bool berries = p.Type == PlaceType.BerryPatch, mushrooms = p.Type == PlaceType.MushroomWood;
                for (int z = Clamp((pz - reach) / Side); z <= Clamp((pz + reach) / Side); z++)
                for (int x = Clamp((px - reach) / Side); x <= Clamp((px + reach) / Side); x++)
                {
                    int i = z * C + x, mx = Middle(x), mz = Middle(z);
                    // Ragged, so that no clearing is a circle.
                    int d = Far(mx, mz, px, pz) - (Noise(mx, mz, 13, salt + 112) >> 9);
                    if (mushrooms)
                    {
                        int full = Smooth(r + 10, r, d);
                        if (shore[i] < 60) continue;
                        int dark = 215 * full >> 10;
                        if (old[i] + woods[i] + birch[i] < dark) old[i] = dark - woods[i] - birch[i];
                        flowers[i] = Mix(flowers[i], 0, full);
                        continue;
                    }
                    int keep = Smooth(r + 1, r + 9, d);
                    if (berries) keep = 300 + keep * 724 / 1024;
                    woods[i] = woods[i] * keep >> 10;
                    old[i] = old[i] * keep >> 10;
                    birch[i] = birch[i] * keep >> 10;
                    if (p.Type == PlaceType.Quarry && p.Look == 1)
                    {
                        int broken = Smooth(r + 9, r - 2, d);
                        rock[i] = Math.Max(rock[i], broken * 50 >> 10);
                        stones[i] = Math.Max(stones[i], Smooth(r + 14, r, d) * 200 >> 10);
                    }
                    else if (p.Type != PlaceType.Cave && p.Type != PlaceType.BearDen) stones[i] = stones[i] * keep >> 10;
                    else stones[i] = Math.Max(stones[i], (Smooth(r + 16, r + 4, d) * Smooth(r - 3, r + 3, d) >> 10) * 150 >> 10);
                    if (p.Type == PlaceType.Clearing || berries) flowers[i] = Math.Max(flowers[i], Smooth(r + 5, r - 5, d) * (berries ? 90 : 190) >> 10);
                    else if (p.Type == PlaceType.Cabin) flowers[i] = Mix(flowers[i], 0, Smooth(17, 10, d));
                }
            }

            /// <summary>Each land's cabin in its own surroundings; and the room the valley's old tree needs.</summary>
            private void Setting()
            {
                if (kind == LandKind.Valley && Giant(out int gx, out int gz)) Clear(gx, gz, 14, 26);
                for (int z = Clamp(homeZ / Side - 14); z <= Clamp(homeZ / Side + 14); z++)
                for (int x = Clamp(homeX / Side - 14); x <= Clamp(homeX / Side + 14); x++)
                {
                    int i = z * C + x, d = Far(Middle(x), Middle(z), homeX, homeZ);
                    int ring = Smooth(14, 22, d) * Smooth(56, 40, d) >> 10;
                    if (ring == 0 || shore[i] < 30) continue;
                    // Among birches by the lake; on bare rock over the sea and high on the slope.
                    if (kind == LandKind.Valley)
                    {
                        birch[i] = Math.Max(birch[i], ring * 230 >> 10);
                        woods[i] = woods[i] * (1024 - ring) >> 10;
                        old[i] = old[i] * (1024 - ring) >> 10;
                    }
                    else if (kind == LandKind.Coast || kind == LandKind.Mountains)
                    {
                        rock[i] = Math.Max(rock[i], ring * 55 >> 10);
                        stones[i] = Math.Max(stones[i], ring * 170 >> 10);
                        woods[i] = woods[i] * (1024 - ring / 2) >> 10;
                    }
                }
            }

            /// <summary>What must be seen is seen: the yard is open to the lake, and every ruin, camp and tower stands in a gap.</summary>
            private IEnumerable<int> View()
            {
                Yard(95, 30, out int yardX, out int yardZ);
                Clear(yardX / 10, yardZ / 10, 17, 25, true);
                // From the first view to the water nothing stands before the cabin; the trees beside one stay and frame it.
                for (int s = 0; s < 60; s += 5)
                    Clear(startX + (homeX - startX) * s / 60, startZ + (homeZ - startZ) * s / 60, s > 0 && s < 12 ? 9 : 6, 14, true);
                yield return 0;
                int seen = 0;
                foreach (MapPlace p in spots)
                {
                    if (!Faces(p.Type)) continue;
                    if (++seen % 4 == 0) yield return seen;
                    int x = (int)p.X + Mid, z = (int)p.Z + Mid, r = (int)p.Radius, far = r + 40;
                    Front(p, out int fx, out int fz);
                    for (int s = r; s < r + 22; s += 6) Clear(x + fx * s / 1024, z + fz * s / 1024, 5, 11);
                    // Behind it the gap goes on to the lake, if one is near, and else until the mist closes it.
                    for (int s = r; s <= 130; s += 10)
                        if (lake[At(x - fx * s / 1024, z - fz * s / 1024)] < 0)
                        {
                            far = s;
                            break;
                        }
                    for (int s = r; s < far; s += 6) Clear(x - fx * s / 1024, z - fz * s / 1024, 4 + s / 14, 10 + s / 14);
                }
            }

            /// <summary>No trees within the first distance, all of them beyond the second.</summary>
            private void Clear(int px, int pz, int none, int all, bool rocks = false)
            {
                for (int z = Clamp((pz - all) / Side); z <= Clamp((pz + all) / Side); z++)
                for (int x = Clamp((px - all) / Side); x <= Clamp((px + all) / Side); x++)
                {
                    int keep = Smooth(none, all, Far(Middle(x), Middle(z), px, pz)), i = z * C + x;
                    woods[i] = woods[i] * keep >> 10;
                    old[i] = old[i] * keep >> 10;
                    birch[i] = birch[i] * keep >> 10;
                    if (rocks) stones[i] = stones[i] * keep >> 10;
                }
            }

            /// <summary>Does water lie before the house, 13 and 20 m out, as Goals.WaterAhead asks?</summary>
            private bool WaterBefore(WorldData world)
            {
                float Ground(int far) => world.Height(homeX - Mid + frontX * far / 1024f, homeZ - Mid + frontZ * far / 1024f);
                return Ground(13) < WorldData.WaterLevel && Ground(20) < WorldData.WaterLevel - .4f;
            }

            /// <summary>
            /// Where one stands at first: on the shore, with the lit front of the cabin across the water. Of many spots
            /// near the planned one the first from which nothing that grows and no hump of land hides it.
            /// </summary>
            private IEnumerable<int> FirstLook(WorldData world)
            {
                const float room = 52f, eye = 1.65f;
                float homeAtX = homeX - Mid, homeAtZ = homeZ - Mid, midX = startX - Mid, midZ = startZ - Mid;
                var plants = new List<Plant>();
                var rocks = new List<Rock>();
                Scatter.Plants(world, midX - room / 2, midZ - room / 2, room, plants);
                plants.RemoveAll(plant => plant.Kind != PlantKind.Bush && plant.Height < .8f);
                yield return 0;
                Scatter.Trees(world, midX - room / 2, midZ - room / 2, room, plants);
                yield return 0;
                Scatter.Rocks(world, midX - room / 2, midZ - room / 2, room, rocks);
                rocks.RemoveAll(rock => rock.Sy < .4f);
                float floor = world.Height(homeAtX, homeAtZ);

                int best = int.MinValue, atX = startX * 10, atZ = startZ * 10;
                for (int spot = 0; spot < 13 * 13; spot++)
                {
                    if (spot % 13 == 0) yield return spot;
                    int dz = spot / 13 * 2 - 12, dx = spot % 13 * 2 - 12;
                    float x = midX + dx, z = midZ + dz, tox = homeAtX - x, toz = homeAtZ - z, far = (float)Math.Sqrt(tox * tox + toz * toz);
                    if (far < 52f || far > 83f || walk[At(startX + dx, startZ + dz)] == Never) continue;
                    tox /= far;
                    toz /= far;
                    int score = -(dx * dx + dz * dz) * 2;
                    float ground = world.Height(x, z), low = ground, high = ground;
                    for (int turn = 0; turn < 16; turn += 2)
                    {
                        Way(turn, out int wx, out int wz);
                        float there = world.Height(x + wx * 2f / 1024f, z + wz * 2f / 1024f);
                        low = Math.Min(low, there);
                        high = Math.Max(high, there);
                    }
                    if (low < WorldData.WaterLevel + .25f) score -= 3000;
                    if (high - low > .4f) score -= 1000 + (int)((high - low) * 500f);
                    for (float d = 2f; d < far - 8f; d += 2f)
                        if (world.Height(x + tox * d, z + toz * d) > ground + eye - .4f + (floor + 1f - ground - eye) * d / far)
                        {
                            score -= 1500;
                            break;
                        }

                    void Hides(float px, float pz, float half, float top)
                    {
                        float ox = px - x, oz = pz - z, ahead = ox * tox + oz * toz, beside = Math.Abs(ox * toz - oz * tox) - half;
                        float gap = (float)Math.Sqrt(ox * ox + oz * oz) - half;
                        if (gap < 1.5f || ahead > 0f && gap < 6.3f && ahead > .5f * Math.Abs(ox * toz - oz * tox)) score -= 600;
                        if (ahead > 0f && ahead < far && top > ground + eye + (floor + .6f - ground - eye) * ahead / far && beside < .8f + 5f * ahead / far) score -= 900;
                    }
                    foreach (Plant p in plants) Hides(p.X, p.Z, p.Kind == PlantKind.Pine ? .3f : p.Width / 2, p.Y + p.Height);
                    foreach (Rock p in rocks) Hides(p.X, p.Z, Math.Max(p.Sx, p.Sz) / 2, p.Y + p.Sy);
                    if (score <= best) continue;
                    best = score;
                    atX = (startX + dx) * 10;
                    atZ = (startZ + dz) * 10;
                }
                // The search above knows only what grows near the spot itself, and takes its best even when that one is
                // hidden. So the whole line to the cabin is looked along once more; only a hidden spot gives way.
                yield return 0;
                var along = new List<Plant>();
                var stone = new List<Rock>();
                const float all = 200f;
                float west = (midX + homeAtX - all) / 2f, south = (midZ + homeAtZ - all) / 2f;
                Scatter.Plants(world, west, south, all, along);
                along.RemoveAll(plant => plant.Kind != PlantKind.Bush && plant.Height < .8f);
                yield return 0;
                Scatter.Trees(world, west, south, all, along);
                Scatter.Rocks(world, west, south, all, stone);
                stone.RemoveAll(rock => rock.Sy < .4f);
                yield return 0;

                bool Open(float x, float z, List<Plant> hiding = null)
                {
                    float tox = homeAtX - x, toz = homeAtZ - z, far = (float)Math.Sqrt(tox * tox + toz * toz), up = world.Height(x, z) + eye;
                    tox /= far;
                    toz /= far;
                    // The line of sight to the cabin's window, a little under it to be sure.
                    float Line(float d) => up + (floor + .95f - up) * d / far;
                    for (float d = 1f; d < far - 7f; d += 1f)
                        if (!world.Underwater(x + tox * d, z + toz * d) && world.Height(x + tox * d, z + toz * d) > Line(d) && hiding == null) return false;
                    bool Clear(float px, float pz, float half, float top)
                    {
                        float ox = px - x, oz = pz - z, ahead = ox * tox + oz * toz, beside = Math.Abs(ox * toz - oz * tox);
                        if ((float)Math.Sqrt(ox * ox + oz * oz) - half < 6.05f && ahead > beside * .6f) return false;
                        return !(ahead > 0f && ahead < far - 9f && top > Line(ahead) && beside - half < .55f + 4f * ahead / far);
                    }
                    foreach (Plant p in along)
                        if (!Clear(p.X, p.Z, p.Kind == PlantKind.Pine ? .3f : p.Width / 2, p.Y + p.Height))
                        {
                            if (hiding == null) return false;
                            hiding.Add(p);
                        }
                    foreach (Rock p in stone)
                        if (!Clear(p.X, p.Z, Math.Max(p.Sx, p.Sz) / 2, p.Y + p.Sy))
                            return false;
                    return hiding == null || hiding.Count == 0;
                }

                if (!Open(atX / 10f - Mid, atZ / 10f - Mid))
                {
                    int nearest = int.MaxValue;
                    for (int dz = -34; dz <= 34; dz += 1)
                    {
                        yield return 0;
                        for (int dx = -34; dx <= 34; dx += 1)
                        {
                            float x = midX + dx, z = midZ + dz, tox = homeAtX - x, toz = homeAtZ - z, far = (float)Math.Sqrt(tox * tox + toz * toz);
                            if (dx * dx + dz * dz >= nearest || far < 51f || far > 84f || walk[At(startX + dx, startZ + dz)] == Never) continue;
                            // The lit front still looks this way.
                            if (-(tox * frontX + toz * frontZ) / far < .35f * 1024f) continue;
                            float low = world.Height(x, z), high = low;
                            for (int turn = 0; turn < 16; turn += 2)
                            {
                                Way(turn, out int wx, out int wz);
                                float there = world.Height(x + wx * 2f / 1024f, z + wz * 2f / 1024f);
                                low = Math.Min(low, there);
                                high = Math.Max(high, there);
                            }
                            if (low < WorldData.WaterLevel + .15f || high - low > .65f || !Open(x, z)) continue;
                            // And still across the water, where there is any.
                            int wet = 0, steps = 0;
                            for (float d = 1f; d < far - 7f; d += 1f, steps++)
                                if (world.Underwater(x + tox / far * d, z + toz / far * d))
                                    wet++;
                            if (WaterBefore(world) && wet * 3 < steps) continue;
                            nearest = dx * dx + dz * dz;
                            atX = (startX + dx) * 10;
                            atZ = (startZ + dz) * 10;
                        }
                    }
                }
                // No open spot anywhere near: where something grows in the way of this one the ground is worn bare, so
                // that it does not grow there (a wild bush has no paint of its own to take away).
                // A huge world lays its ground only as it is looked at, so nothing painted here would stay.
                var hiding = new List<Plant>();
                if (!world.Huge && !Open(atX / 10f - Mid, atZ / 10f - Mid, hiding))
                    foreach (Plant plant in hiding)
                    {
                        int cx = (int)Math.Floor(plant.X + world.Half), cz = (int)Math.Floor(plant.Z + world.Half);
                        for (int z = Math.Max(0, cz - 1); z <= Math.Min(world.Size - 1, cz + 1); z++)
                        for (int x = Math.Max(0, cx - 1); x <= Math.Min(world.Size - 1, cx + 1); x++)
                        {
                            foreach (PaintLayer layer in world.Painted) layer.Set(x, z, 0);
                            world.Maps[(int)Layer.Ground][world.Cell(x, z)] = GroundPaint.Pack(GroundKind.Sand, 46);
                        }
                    }
                for (int i = 0; i < spots.Count; i++)
                {
                    MapPlace p = spots[i];
                    if (p.Type != PlaceType.Start) continue;
                    p.X = atX / 10 - Mid;
                    p.Z = atZ / 10 - Mid;
                    // The cabin stands a little right of the middle.
                    p.Yaw = (Yaw(homeX * 10 - atX, homeZ * 10 - atZ) + 356f) % 360f;
                    spots[i] = p;
                }
                // From where one stands along the shore into the yard and on to the steps.
                var path = new List<(int x, int z)> { (atX, atZ) };
                Follow(path, At(atX / 10, atZ / 10), 50, 2);
                Yard(105, -8, out int yardX, out int yardZ);
                Yard(47, -12, out int stepsX, out int stepsZ);
                path.Add((yardX, yardZ));
                path.Add((stepsX, stepsZ));
                trails.Insert(0, path);
            }

            /// <summary>Lays the plan out a metre at a time, smooth in every direction, and hands over the places.</summary>
            /// <summary>
            /// A house by the sea, and the spot where one first stands, lie on the game's beach: there the heights
            /// are added to the sand, not to the ground as it was, and the yard stood under water. About both the
            /// land is chosen so that the ground comes out level at the pad's height. In the plan's metres;
            /// <paramref name="e"/> is tenths of a metre to the water.
            /// </summary>
            private int Dooryard(int land, int x, int z, int e, WorldData on)
            {
                // A dry home by the sea stands on the sand too; inland of it nothing is to be done.
                // The sea begins where the plan is 25 tenths from water: the sand is counted from there.
                int d = Math.Max(0, e - 25);
                if (!Salt || d >= 150) return land;
                int home = Smooth(40, 17, Far(x, z, homeX, homeZ)), start = Smooth(28, 14, Far(x, z, startX, startZ));
                if (home == 0 && start == 0) return land;
                // The first two pads are the house's and the start's, in true heights.
                // Never lower than a house by the water is built.
                int level = Math.Max(-65, (pads[0].Level * home + pads[1].Level * start) / (home + start));
                int sand = (int)Math.Round(WorldData.WaterLevel * M) + d * M * 85 / 10000;
                int inland = Smooth(60, 130, d);
                float half = on.Size / 2f, off = (on.Size - WorldData.BigSize) / 2f;
                int ground = (int)Math.Round(on.Base(x + off + .5f - half, z + off + .5f - half) * M);
                return Mix(land, level - (sand * (1024 - inland) + ground * inland) / 1024, Math.Max(home, start) * Smooth(150, 100, d) >> 10);
            }

            public IEnumerable<int> Lay(WorldData world)
            {
                int size = world.Size;
                byte[] wet = world.Maps[(int)Layer.Water], ground = world.Maps[(int)Layer.Ground], sea = world.Maps[(int)Layer.Sea];
                PaintLayer Brush(BrushRecipe recipe)
                {
                    PaintLayer layer = world.Find(recipe.Id);
                    if (layer == null) world.Painted.Add(layer = new PaintLayer(recipe, size));
                    return layer;
                }
                PaintLayer[] brushes = { Brush(BrushRecipe.Forest), Brush(OldWood), Brush(BirchWood), Brush(BrushRecipe.Meadow), Brush(BrushRecipe.Rocks) };
                int[][] plans = { h, lake, rock, woods, old, birch, flowers, stones };
                var row = new int[plans.Length][];
                for (int f = 0; f < plans.Length; f++) row[f] = new int[C];
                // Far from any lake its distance is of no use, and small numbers stay exact.
                for (int i = 0; i < Cells; i++) lake[i] = Math.Min(lake[i], 4000);
                yield return 0;

                var weights = new int[8, 4];
                for (int a = 1; a < 8; a += 2)
                {
                    weights[a, 0] = (8 - a) * (8 - a) * (8 - a);
                    weights[a, 1] = 3 * a * a * a - 48 * a * a + 2048;
                    weights[a, 2] = -3 * a * a * a + 24 * a * a + 192 * a + 512;
                    weights[a, 3] = a * a * a;
                }
                const int whole = 3072, fine = 8;
                var land = new int[size];
                var lowest = new int[size];
                for (int z = 0; z < size; z++)
                {
                    int k = 2 * z - 3 + 8, i0 = k / 8 - 1, a = k % 8;
                    int z0 = Clamp(i0 - 1) * C, z1 = Clamp(i0) * C, z2 = Clamp(i0 + 1) * C, z3 = Clamp(i0 + 2) * C;
                    int w0 = weights[a, 0], w1 = weights[a, 1], w2 = weights[a, 2], w3 = weights[a, 3];
                    for (int f = 0; f < plans.Length; f++)
                    {
                        int[] from = plans[f], to = row[f];
                        for (int x = 0; x < C; x++)
                            to[x] = (from[z0 + x] * w0 + from[z1 + x] * w1 + from[z2 + x] * w2 + from[z3 + x] * w3) / (whole / fine);
                    }
                    for (int x = 0; x < size; x++)
                    {
                        k = 2 * x - 3 + 8;
                        i0 = k / 8 - 1;
                        a = k % 8;
                        int x0 = Clamp(i0 - 1), x1 = Clamp(i0), x2 = Clamp(i0 + 1), x3 = Clamp(i0 + 2);
                        w0 = weights[a, 0];
                        w1 = weights[a, 1];
                        w2 = weights[a, 2];
                        w3 = weights[a, 3];
                        int Value(int f)
                        {
                            int[] r = row[f];
                            return (r[x0] * w0 + r[x1] * w1 + r[x2] * w2 + r[x3] * w3) / (whole * fine);
                        }
                        int c = z * size + x;
                        land[x] = Value(0);
                        int e = Value(1);
                        // About the house and where one sets out the water is painted as a lake's: the sea's beach
                        // would tilt the ground there and leave only a shallow before the deck. The sea begins a
                        // little further out, and the two overlap so that no bar is left between them.
                        int fromHome = Salt ? Far(x, z, homeX, homeZ) : 0, fromStart = Salt ? Far(x, z, startX, startZ) : 0;
                        // By the sea: as low as the heights may go here and leave causeway and beach dry.
                        lowest[x] = Salt && e < 130 && fromHome >= 30 && fromStart >= 18 ? e < 0 ? M / 20 : -M / 8 : int.MinValue;
                        if (e < 25)
                        {
                            byte wetness = (byte)Math.Min(255, (25 - e) * 255 / 35);
                            if (!Salt || fromHome < 60 || fromStart < 40) wet[c] = wetness;
                            if (Salt && fromHome >= 45 && fromStart >= 28) sea[c] = wetness;
                        }
                        int bare = Value(2);
                        if (bare >= 14) ground[c] = GroundPaint.Pack(GroundKind.Rock, bare);
                        if (e < 15) continue;
                        for (int f = 0; f < brushes.Length; f++)
                        {
                            int strength = Value(f + 3);
                            // A trace grows nothing and only swells the file.
                            if (strength >= 10) brushes[f].Set(x, z, (byte)Math.Min(255, strength));
                        }
                    }
                    Level(world, z, land);
                    // Near the sea the game lays these heights on its beach: below zero they would dig pools behind it.
                    for (int x = 0; x < size; x++)
                        if (land[x] < lowest[x]) land[x] = lowest[x];
                    for (int x = 0; x < size; x++) world.Land[z * size + x] = (short)Shaping.Mark(land[x] + 8 >> 4);
                    if (z % 5 == 4) yield return z;
                }

                foreach ((List<(int x, int z)> path, bool spring) in streams)
                {
                    for (int s = 0; s < path.Count; s++)
                    {
                        // A spring is a trickle first.
                        int wide = 21 + Noise(s, 7, 40, salt + 55) * 12 / 4096;
                        Wet(wet, size, path[s].x, path[s].z, spring ? wide * (300 + Smooth(0, 90, s) * 724 / 1024) / 1024 : wide);
                        if (s % 200 == 199) yield return s;
                    }
                }
                world.Coast.Dirty();
                yield return 0;
                foreach (int piece in FirstLook(world)) yield return piece;
                yield return 0;
                for (int t = 0; t < trails.Count; t++)
                {
                    List<(int x, int z)> path = trails[t];
                    for (int s = 1; s < path.Count; s++)
                    {
                        Tread(world, brushes, path[s - 1], path[s], t == 0);
                        if (s % 60 == 59) yield return s;
                    }
                }
                Clay(world);
                world.Spots.AddRange(spots);
                Sights(world);
                Boats(world);
                world.Hour = FirstHour;
                world.CliffChanged();
            }

            /// <summary>Makes the land of one row level where places stand.</summary>
            private void Level(WorldData world, int z, int[] land)
            {
                foreach (Pad pad in pads)
                {
                    if (Math.Abs(z - pad.Z) > pad.Soft) continue;
                    for (int x = Math.Max(0, pad.X - pad.Soft); x <= Math.Min(land.Length - 1, pad.X + pad.Soft); x++)
                    {
                        // From the middle of the cell, in tenths of a metre.
                        int share = Smooth(pad.Soft * 10, pad.Flat * 10, Far(x * 10 + 5, z * 10 + 5, pad.X * 10, pad.Z * 10));
                        if (share == 0) continue;
                        int meadow = (int)Math.Round(world.Base(x + .5f - world.Half, z + .5f - world.Half) * M);
                        land[x] = Mix(land[x], pad.Level - meadow, share);
                    }
                }
            }

            private static void Wet(byte[] wet, int size, int px, int pz, int wide)
            {
                const int reach = 6;
                for (int z = Math.Max(1, pz / 10 - reach); z <= Math.Min(size - 2, pz / 10 + reach); z++)
                for (int x = Math.Max(1, px / 10 - reach); x <= Math.Min(size - 2, px / 10 + reach); x++)
                {
                    int value = (wide + 15 - Far(px, pz, x * 10 + 5, z * 10 + 5)) * 255 / 25, c = z * size + x;
                    if (value > wet[c]) wet[c] = (byte)Math.Min(255, value);
                }
            }

            /// <summary>One step of a footpath: worn ground, and no tree in the way. The one to the door is walked daily.</summary>
            private void Tread(WorldData world, PaintLayer[] brushes, (int x, int z) from, (int x, int z) to, bool daily)
            {
                const int reach = 5;
                byte[] wet = world.Maps[(int)Layer.Water], ground = world.Maps[(int)Layer.Ground];
                long dx = to.x - from.x, dz = to.z - from.z, whole = Math.Max(1, dx * dx + dz * dz);
                for (int z = Math.Max(0, Math.Min(from.z, to.z) / 10 - reach); z <= Math.Min(world.Size - 1, Math.Max(from.z, to.z) / 10 + reach); z++)
                for (int x = Math.Max(0, Math.Min(from.x, to.x) / 10 - reach); x <= Math.Min(world.Size - 1, Math.Max(from.x, to.x) / 10 + reach); x++)
                {
                    int px = x * 10 + 5, pz = z * 10 + 5, c = z * world.Size + x;
                    long t = Math.Max(0, Math.Min(1024, ((px - from.x) * dx + (pz - from.z) * dz) * 1024 / whole));
                    int d = Far(px, pz, from.x + (int)(dx * t >> 10), from.z + (int)(dz * t >> 10));
                    // The way to the door also goes along the very edge of the water.
                    if (wet[c] > (daily ? 140 : 0) || Built(x, z)) continue;
                    int keep = Smooth(18, 36, d);
                    if (keep < 1024)
                        for (int f = 0; f < (daily ? brushes.Length : 3); f++)
                        {
                            byte was = brushes[f].At(x, z);
                            if (was > 0) brushes[f].Set(x, z, (byte)Math.Min((int)was, 255 * keep >> 10));
                        }
                    // Here and there the grass has closed over it again.
                    int worn = Smooth(12, 3, d) * (daily ? 34 : Smooth(900, 1700, Noise(x, z, 19, salt + 113)) * 40 >> 10) >> 10;
                    if (worn >= 12 && (daily || ground[c] == 0)) ground[c] = GroundPaint.Pack(GroundKind.Sand, worn);
                }
            }

            /// <summary>The clay pit's floor is bare.</summary>
            private void Clay(WorldData world)
            {
                foreach (MapPlace p in spots)
                {
                    if (p.Type != PlaceType.Quarry || p.Look != 0) continue;
                    int px = (int)p.X + Mid, pz = (int)p.Z + Mid, r = (int)p.Radius;
                    for (int z = pz - r - 3; z <= pz + r + 3; z++)
                    for (int x = px - r - 3; x <= px + r + 3; x++)
                    {
                        int d = Far(x, z, px, pz) + (Noise(x, z, 6, salt + 114) - 2048) / 700, share = Smooth(r, r - 5, d) * 46 >> 10;
                        if (share >= 12) world.Maps[(int)Layer.Ground][world.Cell(x, z)] = GroundPaint.Pack(GroundKind.Sand, share);
                    }
                }
            }
        }
    }
}
