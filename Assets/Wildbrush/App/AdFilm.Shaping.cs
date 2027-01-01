#if !UNITY_WEBGL || UNITY_EDITOR
using System.Collections;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Adventure.Play;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.App
{
    // Making a world from above: the brush paints as a hand does; its ring is seen, the toolbar is not.
    internal sealed partial class AdFilm
    {
        private const float Warm = 17.9f;

        private void Shaping(AdDirector director)
        {
            director.Add(AdRules.Hills, () => Hills(director));
            director.Add(AdRules.River, () => River(director));
            director.Add(AdRules.Tower, () => Tower(director));
            director.Add(AdRules.Drop, () => DropIn(director));
        }

        private void Hour(float hour)
        {
            studio.World.Hour = hour;
            studio.World.Stopped = true;
        }

        private System.Random Dice(int salt) => new System.Random(unchecked(report.seed * 131 + salt));

        private void Orbit(float yaw, float pitch, float distance, Vector3 target) => studio.Orbit.Place(yaw, pitch, distance, target);

        /// <summary>An empty land (or as <paramref name="before"/> paints it), built and settled.</summary>
        private IEnumerator Land(System.Action before, float hour)
        {
            studio.StepOut();
            studio.Wipe();
            studio.World.Seed = report.seed;
            before?.Invoke();
            Hour(hour);
            studio.ShowWorld();
            for (int i = 0; i < 60; i++) yield return null;
        }

        /// <summary>Strokes painted without anybody seeing it.</summary>
        private void Paint(Tool tool, float radius, params Vector2[] path)
        {
            var brush = new Painting(studio.World);
            brush.Begin(tool, radius, path[0].x, path[0].y);
            for (int i = 1; i < path.Length; i++)
            for (int k = 1; k <= 12; k++)
            {
                Vector2 p = Vector2.Lerp(path[i - 1], path[i], k / 12f);
                brush.Extend(p.x, p.y);
            }
            brush.End();
        }

        private sealed class Stroke
        {
            public Tool Tool;
            public float Radius, From, To;
            public Vector2[] Path;
            public bool Down, Done;
        }

        private static Stroke Line(Tool tool, float radius, float from, float to, params Vector2[] path) =>
            new Stroke { Tool = tool, Radius = radius, From = from, To = to, Path = path };

        /// <summary>Roll for some seconds, painting the strokes at their times while <paramref name="each"/> moves the view.</summary>
        private IEnumerator Painted(string name, float seconds, System.Action<float> each, params Stroke[] strokes)
        {
            seconds = AdRules.Seconds(seconds);
            each(0f);
            for (int i = 0; i < 30; i++) yield return null;
            Roll(name);
            while (Clip < seconds)
            {
                float t = Clip;
                foreach (Stroke s in strokes)
                {
                    if (s.Done || t < s.From) continue;
                    float along = Mathf.Clamp01((t - s.From) / (s.To - s.From)) * (s.Path.Length - 1);
                    int i = Mathf.Max(0, Mathf.Min((int)along, s.Path.Length - 2));
                    Vector2 p = s.Path.Length == 1 ? s.Path[0] : Vector2.Lerp(s.Path[i], s.Path[i + 1], along - i);
                    // A thing is put down once; a brush is drawn on.
                    if (!s.Down || s.Path.Length > 1) studio.Draw(s.Tool, s.Radius, p, !s.Down);
                    s.Down = true;
                    if (t < s.To) continue;
                    s.Done = true;
                    studio.Lift();
                }
                each(t);
                yield return null;
            }
            studio.Lift();
        }

        private IEnumerator Hills(AdDirector director)
        {
            var dice = Dice(1);
            float turn = (float)dice.NextDouble() * 30f - 15f;
            yield return Land(null, Warm);
            director.After = () => Atmosphere.Thick(.55f);
            yield return Painted(AdRules.Hills, 5.5f, t => Orbit(turn - 12f + 4f * t, 27f, 105f - 3f * t, Vector3.zero),
                Line(Tool.Hills, 16f, .2f, 2f, new Vector2(-48, 22), new Vector2(-20, 40), new Vector2(6, 36)),
                Line(Tool.Hills, 14f, 2.2f, 3.6f, new Vector2(44, 26), new Vector2(34, 2), new Vector2(40, -18)),
                Line(Tool.Hills, 12f, 3.8f, 5.1f, new Vector2(-40, -20), new Vector2(-16, -8), new Vector2(0, 10)));
            Atmosphere.Thick(0f);
        }

        private IEnumerator River(AdDirector director)
        {
            var dice = Dice(2);
            float turn = (float)dice.NextDouble() * 30f - 15f;
            yield return Land(() =>
            {
                Paint(Tool.Hills, 16f, new Vector2(-48, 22), new Vector2(-20, 40), new Vector2(6, 36));
                Paint(Tool.Hills, 14f, new Vector2(44, 26), new Vector2(34, 2), new Vector2(40, -18));
            }, 17f);
            yield return Painted(AdRules.River, 6f, t => Orbit(turn - 10f + 4f * t, 40f, 110f - 5f * t, Vector3.zero),
                Line(Tool.Water, 8f, .2f, 2.4f, new Vector2(2, 70), new Vector2(18, 30), new Vector2(6, 2), new Vector2(22, -30), new Vector2(12, -64)),
                Line(Tool.Forest, 18f, 2.5f, 3.7f, new Vector2(-34, -30), new Vector2(-14, -4), new Vector2(-26, 14)),
                Line(Tool.Forest, 18f, 3.7f, 4.8f, new Vector2(48, -36), new Vector2(40, 0), new Vector2(52, 30)),
                Line(Tool.Forest, 16f, 4.8f, 5.7f, new Vector2(-50, -4), new Vector2(-30, -48), new Vector2(0, -44)));
        }

        private IEnumerator Tower(AdDirector director)
        {
            var dice = Dice(3);
            float turn = (float)dice.NextDouble() * 20f - 10f;
            yield return Land(null, Warm);
            Shaping_Cliff();
            var stand = new Vector2(12f, 0f);
            bool placed = false, lit = false;
            yield return Painted(AdRules.Tower, 6f, t =>
                {
                    Orbit(62f + turn + 3f * t, 24f, 90f - 4f * t, new Vector3(16f, 2f, 0f));
                    // Dusk comes while the view swings.
                    Hour(Mathf.Lerp(Warm, 19.6f, AdRules.Ease((t - 3f) / 2.6f)));
                    if (!placed)
                        foreach (Thing thing in studio.World.Things)
                            if (thing.Kind == ThingKind.Lighthouse)
                            {
                                placed = true;
                                LighthouseLife.Of(studio.World, thing).Set = false;
                            }
                    if (lit || t < 4.6f) return;
                    lit = true;
                    foreach (Thing thing in studio.World.Things)
                        if (thing.Kind == ThingKind.Lighthouse) LighthouseLife.Of(studio.World, thing).Set = true;
                },
                Line(Tool.Sea, 28f, .1f, 1.1f, new Vector2(52, 90), new Vector2(46, 0), new Vector2(52, -90)),
                Line(Tool.Sea, 28f, 1.1f, 1.7f, new Vector2(90, -90), new Vector2(90, 90)),
                Line(Tool.Cliff, 10f, 1.8f, 3.2f, new Vector2(20, -34), new Vector2(18, -8), new Vector2(22, 24)),
                Line(Tool.Place(ThingKind.Lighthouse), 8f, 3.5f, 3.6f, stand));
            if (!placed) yield return AdDirector.Failed("the lighthouse did not find its place");
        }

        private static void Shaping_Cliff() => World.Shaping.CliffHeight = 13f;

        private IEnumerator DropIn(AdDirector director)
        {
            var dice = Dice(4);
            yield return Land(() => DemoWorld.Paint(studio.World), 17.4f);
            WorldData world = studio.World;
            Cabin cabin = world.Cabins[0];
            float floor = CabinPlan.Base(world, cabin);
            var home = new Vector3(cabin.X, floor, cabin.Z);

            // The side of the cabin with the freest way in, starting from the one the number picks.
            var plants = new System.Collections.Generic.List<Plant>();
            var trunks = new System.Collections.Generic.List<Vector2>();
            Scatter.Trees(world, cabin.X - 40f, cabin.Z - 40f, 80f, plants);
            foreach (Plant tree in plants) trunks.Add(new Vector2(tree.X, tree.Z));
            float start = dice.Next(36) * 10f;
            Vector3 end = default;
            bool found = false;
            for (int i = 0; i < 36 && !found; i++)
            {
                Vector3 side = Quaternion.Euler(0f, start + i * 10f, 0f) * Vector3.forward;
                end = home + side * 12f;
                end.y = Mathf.Max(world.Height(end.x, end.z), WorldData.WaterLevel) + 1.65f;
                found = AdRules.Sees(end + side * 6f, home + side * 4f, trunks, 2.5f) && world.Height(end.x, end.z) > WorldData.WaterLevel;
            }
            if (!found) yield return AdDirector.Failed("no free way to the cabin");

            Vector3 away = new Vector3(end.x - home.x, 0f, end.z - home.z).normalized;
            var high = home + away * 12f + Vector3.up * 150f;
            studio.View.Finish(end, view, true);
            studio.View.Light(home);
            director.After = () => Atmosphere.Thick(0f);
            const float seconds = 6f;
            yield return Painted(AdRules.Drop, seconds, t =>
            {
                float down = AdRules.Ease(t / (seconds - .6f));
                // Straight down first, levelling out only near the ground.
                var eye = Vector3.Lerp(high, end, down);
                eye.y = Mathf.Lerp(high.y, end.y, 1f - (1f - down) * (1f - down));
                Vector3 look = home + Vector3.up * Mathf.Lerp(0f, 2.2f, down);
                director.Aim(eye, look, Mathf.Lerp(40f, 55f, down));
                Atmosphere.Fog(1f - down, Vector3.Distance(eye, look));
            });
        }
    }
}
#endif
