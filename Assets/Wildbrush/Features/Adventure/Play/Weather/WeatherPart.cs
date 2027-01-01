using UnityEngine;
using UnityEngine.Rendering;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The weather on foot: it follows <see cref="WeatherPlan"/> and tells the shaders. Rain is one mesh that
    /// Scenery/Resources/Rain.shader moves; clouds, wet ground, rings on the water and the break afterwards are
    /// in Air.hlsl and Water.shader; the look's numbers are look.json's <c>weather.*</c>. In winter the rain is
    /// the season's own snow. Nothing falls under a roof: rooms that Play.Lamps knows stay dry by themselves,
    /// and under any other roof or in a cave the rain keeps away from the eye.
    /// </summary>
    public sealed class WeatherPart : Part, IRain
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join() => Parts.Add("weather", 15, () => new WeatherPart());

        private const int Strokes = 1400, Curtains = 22, Drops = 160;
        private static readonly int RainId = Shader.PropertyToID("_Rain"), WeatherId = Shader.PropertyToID("_Weather"),
            MoreId = Shader.PropertyToID("_Weather2"), SnowId = Shader.PropertyToID("_SnowHold");

        /// <summary>0 dry to 1 pouring, as it is heard: snow makes no sound, and deep in a cave it is far away.</summary>
        public float Rain { get; private set; }
        /// <summary>The weather of this moment.</summary>
        public WeatherNow Now { get; private set; }

        /// <summary>To look at it without waiting for the day: <c>-weather rain</c>, <c>after</c>, <c>mist</c>, <c>wind</c> or <c>clear</c>.</summary>
        public static string Forced;

        private GameObject shown;
        private MeshRenderer drawn;
        private Mesh mesh;
        private Material material;
        private float hole;
        private int toldDay;

        public override void Begin()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-weather");
            if (at >= 0 && at + 1 < args.Length) Forced = args[at + 1];
            var shader = Resources.Load<Shader>("Rain");
            if (shader != null)
            {
                mesh = Pieces();
                material = new Material(shader);
                shown = new GameObject("Rain");
                shown.transform.SetParent(Play.Root, false);
                shown.AddComponent<MeshFilter>().sharedMesh = mesh;
                drawn = shown.AddComponent<MeshRenderer>();
                drawn.sharedMaterial = material;
                drawn.shadowCastingMode = ShadowCastingMode.Off;
                drawn.receiveShadows = false;
                drawn.enabled = false;
            }
            Tell(default, false);
        }

        public override void Tick(float step)
        {
            WeatherNow now = WeatherPlan.At(Play.World.Seed, Play.State.Day, Play.Hour);
            if (Forced == "rain") now = new WeatherNow { Rain = 1f, Clouds = 1f, Wet = 1f, Wind = .35f };
            else if (Forced == "after") now = new WeatherNow { Clouds = .6f, Wet = .7f, Break = 1f };
            else if (Forced == "mist") now = new WeatherNow { Mist = 1f };
            else if (Forced == "wind") now = new WeatherNow { Wind = 1f };
            else if (Forced == "clear") now = default;
            Now = now;
            bool winter = Play.World.Season == Season.Winter;
            ICaves caves = Play.Get<ICaves>();
            float deep = caves != null && caves.Inside ? caves.Depth : 0f;

            // No rain close round an eye under a roof that is no known room (a tent, a ruin), and none in a cave.
            bool roofed = Play.Walker != null && Play.Walker.Indoors && !(Play.Get<ICabin>()?.Inside ?? false);
            float want = deep > 0f ? Mathf.Lerp(5f, 40f, deep) : roofed ? 3.5f : 0f;
            hole = Mathf.MoveTowards(hole, want, step * 10f);

            Tell(now, winter);
            Rain = winter ? 0f : now.Rain * (1f - .85f * deep);
            Atmosphere.Thick(now.Mist);
            if (drawn != null) drawn.enabled = !winter && (now.Rain > 0f || now.Wet > 0f);

            // Mushrooms grow after it (Gathering).
            if (!winter && now.Rain > .3f && Play.State.Number("rain") != Play.State.Day) Play.State.Numbers["rain"] = Play.State.Day;
            // One soft word as the sky closes in, once for each rain.
            if (now.Clouds > .5f && now.Rain <= 0f && now.Break <= 0f && toldDay != Play.State.Day)
            {
                toldDay = Play.State.Day;
                Play.Say(winter ? "Clouds are coming over. It smells of snow." : "Clouds are coming over. It smells of rain.", 3.5f);
            }
        }

        /// <summary>Hand the weather to every shader; in winter the rain is snow, and nothing is wet.</summary>
        private void Tell(in WeatherNow now, bool winter)
        {
            Look look = Atmosphere.Look;
            float falling = winter ? 0f : now.Rain, slant = look.Get("weather.slant") * (.6f + 1.6f * now.Wind);
            Shader.SetGlobalFloat(RainId, falling);
            Shader.SetGlobalVector(WeatherId, new Vector4(falling, winter ? 0f : now.Wet, now.Clouds, now.Break));
            Shader.SetGlobalVector(MoreId, new Vector4(now.Wind, hole, .8f * slant, .6f * slant));
            // Between snowfalls only a little of the winter's snow is in the air.
            Shader.SetGlobalFloat(SnowId, winter ? (1f - look.Get("weather.snowBetween")) * (1f - now.Rain) : 0f);
        }

        public override void End()
        {
            Rain = 0f;
            hole = 0f;
            Tell(default, false);
            Atmosphere.Thick(0f);
            if (shown != null) Object.Destroy(shown);
            if (mesh != null) Object.Destroy(mesh);
            if (material != null) Object.Destroy(material);
        }

        /// <summary>Strokes, curtains and eave drops: a seed, a corner and a kind each, as Scenery/Weather has them.</summary>
        private static Mesh Pieces()
        {
            var random = new Lcg(53);
            int[] counts = { Strokes, Curtains, Drops };
            if (PhoneLook.On)
                for (int k = 0; k < counts.Length; k++) counts[k] = PhoneDetail.Rain(counts[k]);
            int n = counts[0] + counts[1] + counts[2];
            var seeds = new Vector3[n * 4];
            var corners = new Vector2[n * 4];
            var kinds = new Vector2[n * 4];
            var indices = new int[n * 6];
            int piece = 0;
            for (int kind = 0; kind < counts.Length; kind++)
            for (int i = 0; i < counts[kind]; i++, piece++)
            {
                var seed = new Vector3(random.Next(), random.Next(), random.Next());
                for (int k = 0; k < 4; k++)
                {
                    int v = piece * 4 + k;
                    seeds[v] = seed;
                    corners[v] = new Vector2(k == 1 || k == 2 ? 1 : -1, k >= 2 ? 1 : -1);
                    kinds[v] = new Vector2(kind, i / (float)counts[kind]);
                }
                int at = piece * 6, first = piece * 4;
                indices[at] = first;
                indices[at + 1] = first + 3;
                indices[at + 2] = first + 2;
                indices[at + 3] = first;
                indices[at + 4] = first + 2;
                indices[at + 5] = first + 1;
            }
            var made = new Mesh { name = "Rain", indexFormat = IndexFormat.UInt32 };
            made.vertices = seeds;
            made.uv = corners;
            made.uv2 = kinds;
            made.triangles = indices;
            // The shader carries the pieces to the eye: never culled.
            made.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f);
            return made;
        }
    }
}
