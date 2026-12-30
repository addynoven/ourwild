using Wildbrush.Core;

namespace Wildbrush.World
{
    /// <summary>
    /// What each <see cref="BrushTint"/> does to a painted card: a gentle multiply, so shading and
    /// brush marks stay. There is no free colour picker on purpose.
    /// </summary>
    public static class BrushColors
    {
        private static readonly float[][] Times =
        {
            new[] { 1f, 1f, 1f },       // as painted
            new[] { 3.3f, 2.25f, 1.9f }, // snow
            new[] { 1.75f, 1.3f, .55f },  // gold
            new[] { 1.55f, .82f, .55f },  // rust
            new[] { 1.45f, .82f, 1.02f }, // rose
            new[] { .98f, .76f, 1.55f },  // lavender
            new[] { .72f, 1.02f, 1.45f }, // sky
            new[] { .82f, 1.05f, .7f },  // moss
            new[] { .42f, .34f, .36f }    // char
        };

        /// <summary>
        /// True once <see cref="Scatter"/> lays the tints (and the birches' width) on what grows itself. The
        /// brush maker's preview does it until then.
        /// </summary>
        public static readonly bool ScatterPaints = true;
        /// <summary>A birch card is wider for its height than a pine's.</summary>
        public const float BirchWider = .62f / .417f;

        public static void Of(BrushTint tint, out float r, out float g, out float b)
        {
            float[] t = Times[(int)tint];
            r = t[0];
            g = t[1];
            b = t[2];
        }

        /// <summary>
        /// The same for stone, which is lilac to begin with where leaves are dark teal: the leaves' snow would
        /// turn it pink.
        /// </summary>
        public static void OfStone(BrushTint tint, out float r, out float g, out float b)
        {
            Of(tint, out r, out g, out b);
            if (tint != BrushTint.Snow) return;
            r = 1.9f;
            g = 2.2f;
            b = 1.9f;
        }

        public static void Paint(ref Plant plant, BrushTint tint)
        {
            if (tint == BrushTint.None || plant.Kind == PlantKind.Grass) return;
            Of(tint, out float r, out float g, out float b);
            plant.R *= r;
            plant.G *= g;
            plant.B *= b;
            plant.Tinted = true;
        }

        public static void Paint(ref Rock rock, BrushTint tint)
        {
            if (tint == BrushTint.None) return;
            OfStone(tint, out float r, out float g, out float b);
            rock.R *= r;
            rock.G *= g;
            rock.B *= b;
        }
    }
}
