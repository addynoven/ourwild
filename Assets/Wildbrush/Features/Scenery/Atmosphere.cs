using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Wildbrush.World;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// The sky, the fog and the painted filter. The colours of the hour come from one palette (World/Day.cs);
    /// on foot the look of the adventure (<see cref="Scenery.Look"/>) lies over it: fog in layers, the dark front,
    /// the forest floor, night and fire, in four moods. Seen from above nothing of that shows.
    /// </summary>
    public static class Atmosphere
    {
        /// <summary>Fog begins this far off when standing on the ground, in the look there was before.</summary>
        public const float FogStart = 7f, FogDensity = .0215f;

        /// <summary>The look on foot. LookFile fills it from a look.json beside the game.</summary>
        public static Look Look { get; private set; } = new Look();

        private const string SoftKey = "look.softfog";

        /// <summary>The fog's layers and the sunbeams; the paced picture leaves them out on a slow card.</summary>
        public static bool Layers = true;

        /// <summary>"Soft fog" in the settings: the dreamy look, on unless the player says otherwise.</summary>
        public static bool SoftFog
        {
            get => !Look.SwitchedOff;
            set
            {
                Look.SwitchedOff = !value;
                PlayerPrefs.SetInt(SoftKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Day(hourNow);
            }
        }

        /// <summary>Set, and the world on foot looks as it did before the adventure's look. Also <c>-plainlook</c>.</summary>
        public static bool Plain;

        public static void Build(Camera camera)
        {
            RenderSettings.skybox = new Material(Resources.Load<Shader>("Sky"));
            RenderSettings.fog = false; // the shaders do their own coloured haze
            RenderSettings.ambientMode = AmbientMode.Flat;

            camera.clearFlags = CameraClearFlags.Skybox;
            camera.allowHDR = false;
            camera.allowMSAA = true;
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            PhoneLook.Start();
            PaintedFilter.Attach(camera);
            PcLook.Attach(camera);
            PcWater.Attach(camera);
            Quality.Set(Quality.Best);
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-plainlook") >= 0) Plain = true;
            Look.SwitchedOff = PlayerPrefs.GetInt(SoftKey, 1) == 0;
            Look.ByDefault = 1f;
            Look = new Look();
            LookFile.Load();
            DreamyBeams.Attach(camera);
            Fog(0f);
            Day(DayClock.Start);
        }

        private static readonly float[] look = new float[DayPalette.Length];
        private static readonly float[] moods = new float[Look.Moods.Length];
        private static readonly string[] Colours =
            { "_SkyLo0", "_SkyLo1", "_SkyMi0", "_SkyMi1", "_SkyHi0", "_SkyHi1", "_Mist0", "_Mist1", "_Halo" };

        /// <summary>How much stronger than the palette the colours are, over what the look of the hour asks for.</summary>
        public static float Richness;

        /// <summary>The hour the light was last set for.</summary>
        public static float Hour => hourNow;

        private static float hourNow = DayClock.Start, aboveNow, farNow, rich;

        /// <summary>How much of the look on foot shows: 1 on the ground, 0 from above.</summary>
        private static float Ground => Plain ? 0f : 1f - aboveNow;

        /// <summary>How warm windows glow from outside at this hour (Weather hands it to the shaders).</summary>
        public static float WindowWarm { get; private set; }

        /// <summary>0 by day, 1 from dusk through the night.</summary>
        public static float Dusk => Look.Dusk(moods);

        /// <summary>How much the glass of a lit room glows from outside at this hour (Weather hands it to the shaders).</summary>
        public static float RoomGlow { get; private set; }

        /// <summary>How strong the sunbeams are at this hour (DreamyBeams draws them).</summary>
        public static float Beams { get; private set; }

        private static float thick;

        /// <summary>Thick mist of the weather, 0 to 1, over the fog of the hour: the morning after a rain.</summary>
        public static void Thick(float mist)
        {
            mist = Mathf.Clamp01(mist);
            if (Mathf.Abs(mist - thick) < .002f && (mist > 0f || thick == 0f)) return;
            thick = mist;
            Show();
        }

        private static float closed;

        /// <summary>The story's fog over the look of the hour: 1 closed in, 0 as ever, below 0 lifted (to -.5).</summary>
        public static void Closed(float fog)
        {
            fog = Mathf.Clamp(fog, -.5f, 1f);
            if (fog == closed) return;
            closed = fog;
            Show();
        }

        /// <summary>A new look: take it and show it at once.</summary>
        public static void Use(Look next)
        {
            Look = next ?? new Look();
            Day(hourNow);
        }

        /// <summary>Light everything for this hour: sky, fog, land, sun and moon, together.</summary>
        public static void Day(float hour)
        {
            hourNow = hour;
            Look.Weights(hour, moods);
            rich = Richness + Look.Mood("richness", moods) * Ground + (Plain ? 0f : .15f * Look.Dreamy * aboveNow);
            DayPalette.At(hour, look);
            for (int i = 0; i < Colours.Length; i++) Shader.SetGlobalVector(Colours[i], Three(i * 3, 1f));
            Shader.SetGlobalVector("_SunGlow", Three(DayPalette.Glow, look[DayPalette.GlowStrength]));
            Shader.SetGlobalVector("_LandTint", Three(DayPalette.LandTint, look[DayPalette.Faded]));
            Shader.SetGlobalVector("_LandLift", Three(DayPalette.LandLift, 0f));
            Shader.SetGlobalVector("_WindowLight", Three(DayPalette.Window, 1f));
            Shader.SetGlobalFloat("_Haze", look[DayPalette.Haze] * Mathf.Lerp(1f, Look.Mood("haze", moods), Ground));
            Shader.SetGlobalFloat("_Night", look[DayPalette.Night]);
            Shader.SetGlobalFloat("_Lamplight", look[DayPalette.Lamps]);

            // The sun goes once round the sky in a day; the moon stands opposite.
            float turn = (hour - DayClock.Start) * 15f;
            Vector3 sun = Quaternion.Euler(0, -23f + turn, 0) * Vector3.forward;
            Vector3 light = Quaternion.Euler(0, -71.6f + turn, 0) * Vector3.forward * .79f;
            Shader.SetGlobalVector("_SunWay", new Vector4(sun.x, sun.z, 0, 0));
            Shader.SetGlobalVector("_LightDir", new Vector3(light.x, .5f, light.z).normalized);
            float height = Mathf.Sin((hour - 6f) / 12f * Mathf.PI);
            Vector3 disc = new Vector3(sun.x, .12f + .4f * Mathf.Max(height, 0f), sun.z).normalized;
            Shader.SetGlobalVector("_SunDisc", new Vector4(disc.x, disc.y, disc.z, look[DayPalette.Sun]));
            Vector3 moon = new Vector3(-sun.x, .28f + .25f * Mathf.Max(-height, 0f), -sun.z).normalized;
            Shader.SetGlobalVector("_MoonDisc", new Vector4(moon.x, moon.y, moon.z, look[DayPalette.Night]));
            Show();
        }

        /// <summary>
        /// The time of year for every shader: 0 summer, 1 autumn, 2 winter, 3 spring; in between, the one
        /// blends into the next (3.5 is half way from spring to summer).
        /// </summary>
        public static void Season(float season) => Shader.SetGlobalFloat("_Season", Mathf.Repeat(season, 4f));

        /// <summary>0 by day to 1 in the night, at the last hour set.</summary>
        public static float Night => look[DayPalette.Night];

        private static Vector4 Three(int at, float w)
        {
            float grey = look[at] * .3f + look[at + 1] * .55f + look[at + 2] * .15f, k = 1f + rich;
            return new Vector4(grey + (look[at] - grey) * k, grey + (look[at + 1] - grey) * k, grey + (look[at + 2] - grey) * k, w);
        }

        /// <summary>Seen from above, the fog starts further off and lies thinner.</summary>
        public static void Fog(float above, float distance = 0f)
        {
            bool moved = Mathf.Abs(above - aboveNow) > .0005f;
            aboveNow = Mathf.Clamp01(above);
            farNow = distance;
            // The colours of the hour are richer on foot: they follow the eye up and down.
            if (moved) Day(hourNow);
            else Show();
        }

        /// <summary>Fog and the look of the hour, by how far above the ground the eye is.</summary>
        private static void Show()
        {
            float ground = Ground, above = aboveNow;
            float start = Plain ? FogStart : Look.Mood("fogStart", moods), density = Plain ? FogDensity : Look.Mood("fogDensity", moods);
            // The mist of the weather: nearer and thicker, and more of it lying in layers.
            float mist = Plain ? 0f : thick * Look.Get("weather.mist");
            start *= 1f - .45f * Mathf.Min(mist, 1f);
            density *= 1f + .9f * mist;
            start *= 1f - .5f * closed;
            density *= 1f + 1.2f * closed;
            float dream = Plain ? 0f : Look.Dreamy;
            Shader.SetGlobalFloat("_FogStart", Mathf.Lerp(start, farNow * (.75f - .2f * dream), above));
            Shader.SetGlobalFloat("_FogDensity", Mathf.Lerp(density, FogDensity * (.27f + .12f * dream), above));
            Shader.SetGlobalVector("_WetLook", new Vector4(Look.Get("weather.wet", 0), Look.Get("weather.wet", 1), Look.Get("weather.wet", 2), Look.Get("weather.sheen")));
            Shader.SetGlobalVector("_RainLook", new Vector4(Look.Get("weather.strokes"), Look.Get("weather.curtains"), Look.Get("weather.rings"), Look.Get("weather.puddles")));
            Shader.SetGlobalVector("_SkyLook", new Vector4(Look.Get("weather.dull"), Look.Get("weather.air"), Look.Get("weather.break"), 0f));
            // The dark foreground belongs to the ground. On foot the look has its own: only a part of the painted one stays.
            Shader.SetGlobalFloat("_Overhead", above);
            Shader.SetGlobalFloat("_NearShade", (1f - above) * Mathf.Lerp(1f, Look.Get("front.painted"), ground));

            Shader.SetGlobalFloat("_DeepNear", Look.Mood("front", moods) * ground);
            Shader.SetGlobalVector("_LookNear", new Vector4(Look.Mood("frontColour", moods, 0), Look.Mood("frontColour", moods, 1),
                Look.Mood("frontColour", moods, 2), Look.Get("front.down")) * ground);
            Shader.SetGlobalVector("_LookAir", new Vector4(Look.Mood("air", moods, 0), Look.Mood("air", moods, 1), Look.Mood("air", moods, 2),
                Look.Mood("air", moods, 3) * ground));
            Shader.SetGlobalVector("_LookAirWay", new Vector4(Look.Mood("airSun", moods), Look.Mood("stars", moods) * ground, Mathf.Min(1f, Mathf.Max(0f, Look.Mood("mist", moods) + .45f * mist + .4f * closed)) * ground, 0f));
            Shader.SetGlobalVector("_LookFloor", new Vector4(Look.Get("floor.strength") * ground, Look.Get("floor.moss"), Look.Get("floor.leaves"), Look.Get("floor.damp")));
            Shader.SetGlobalVector("_LookRim", Mood3("rim") * ground);
            // From above the tree tops keep a part of the moon's edge.
            Shader.SetGlobalVector("_LookMoon", Mood3("moon") * (ground + .6f * dream * above));
            Shader.SetGlobalVector("_LookFire", new Vector4(Look.Get("fire.warm"), Look.Get("fire.fog"), 0f, 0f) * ground);
            Shader.SetGlobalVector("_LookWater", new Vector4(Look.Get("water.calm"), Look.Get("water.mirror"), Look.Get("water.edge"), 0f) * ground);
            WindowWarm = Look.Mood("window", moods) * ground;
            // Phones and the browser draw one sheet of fog less.
            bool few = PhoneLook.On || Application.platform == RuntimePlatform.WebGLPlayer;
            Shader.SetGlobalVector("_DreamAir", new Vector4(Layers ? Look.Mood("fogLayers", moods) * ground : 0f,
                Look.Mood("fogGlow", moods) * (Plain ? 0f : ground + .25f * above), dream * ground, few ? 1f : 0f));
            // Seen from above: the land clear, soft banks of mist in the low places, moonlight by night.
            Shader.SetGlobalFloat("_DreamHigh", dream * above);
            Beams = Layers ? Look.Mood("beams", moods) * ground : 0f;
            // Rooms: the same seen from the ground and from above.
            RoomGlow = Plain ? 0f : Mathf.Lerp(Look.Get("room.glassDay"), Look.Get("room.glass"), Dusk);
            Shader.SetGlobalVector("_RoomDay", new Vector4(Look.Get("room.day", 0), Look.Get("room.day", 1), Look.Get("room.day", 2), 0f));
            Shader.SetGlobalVector("_RoomWarm", new Vector4(Look.Get("room.warm", 0), Look.Get("room.warm", 1), Look.Get("room.warm", 2), Look.Get("room.corners")));
            // The painted filter: its own dark front lifts a little, and what is near the eye stays sharp.
            PaintedFilter.NearClear = Look.Get("paint.near") * ground;
            PaintedFilter.Open = (1f - Look.Mood("paintFront", moods)) * ground;
            PaintedFilter.DownOpen = Look.Get("front.down") * ground;
        }

        private static Vector4 Mood3(string key) =>
            new Vector4(Look.Mood(key, moods, 0), Look.Mood(key, moods, 1), Look.Mood(key, moods, 2), 0f);
    }
}
