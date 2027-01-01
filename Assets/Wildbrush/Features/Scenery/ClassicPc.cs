using UnityEngine;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// How strong the PC's graphics are in a world of the Classic look: its shadows, the limit on its lamps and fires,
    /// and what the PC's water lays over its own. All the numbers to tune by the pictures are here. Dreamy has its own
    /// (<see cref="PcLook"/>).
    /// </summary>
    public static class ClassicPc
    {
        // What real shade does to a thing's own colour, by the hour: 1 is nothing. A little darker, a little cooler.
        private static readonly Color ShadeDay = new Color(.72f, .75f, .82f);
        private static readonly Color ShadeLow = new Color(.73f, .73f, .80f); // morning and evening
        private static readonly Color ShadeMoon = new Color(.84f, .86f, .92f);
        /// <summary>Under trees Classic paints shade already: 1 = no real shadow on top of it, 0 = both in full.</summary>
        private const float PaintedShadeTakes = .7f;

        // Lamps, stove, campfire and lantern: brighter than the knee is held back, and never comes past the top.
        private const float LightKnee = .74f, LightTop = .98f;

        // The water, how much of each lies over Classic's own (0 = none, 1 = solid).
        private const float WaterShore = .75f, WaterDashes = .5f, WaterPath = .55f, WaterSmear = .3f, WaterPatches = .14f;

        /// <summary>low: how low the sun stands; night: how dark it is.</summary>
        internal static void Apply(float low, float night)
        {
            Color shade = Color.Lerp(Color.Lerp(ShadeDay, ShadeLow, low), ShadeMoon, night);
            Shader.SetGlobalVector("_PcClassicShade", new Vector4(shade.r, shade.g, shade.b, PaintedShadeTakes));
            Shader.SetGlobalVector("_PcBurn", new Vector4(LightKnee, LightTop, 0f, 0f));
            Shader.SetGlobalVector("_PcClassicWater", new Vector4(WaterShore, WaterDashes, WaterPath, WaterSmear));
            Shader.SetGlobalFloat("_PcClassicPatch", WaterPatches);
        }

        /// <summary>No limit on light: Dreamy holds it back its own way, and without the PC's graphics nothing changes.</summary>
        internal static void Drop() => Shader.SetGlobalVector("_PcBurn", Vector4.zero);
    }
}
