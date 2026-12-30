using System;
using System.Collections.Generic;

namespace Wildbrush.World
{
    /// <summary>The twelve brushes that come with the maker. Ordinary recipes, only from what the game paints.</summary>
    public static class OurBrushes
    {
        public static readonly IReadOnlyList<BrushRecipe> All = new[]
        {
            Make("birch-grove", "Birch grove", "tree", GroundLook.Meadow, NoteVoice.Piano, 12, .2f,
                Draws.Deer | Draws.Songbird, true,
                Pine(.6f, 3.6f, 6f, 10f, 10, 11), Grow(GrowKind.Fern, .12f, .4f, .8f),
                Grow(GrowKind.Flower, .1f, .4f, .65f, BrushTint.Snow, .6f), Grass(.2f, .2f)),
            Make("mossy-stones", "Mossy stones", "stones", GroundLook.Woods, NoteVoice.Plop, 5, .3f,
                Draws.Squirrel | Draws.Firefly, false,
                Rock(.5f, 2.2f, .4f, 1.3f, BrushTint.Moss), Tinted(Grow(GrowKind.Fern, .55f, .7f, 1.3f), BrushTint.Moss),
                Grass(-.25f, 0f)),
            Make("lavender-slope", "Lavender slope", "flower", GroundLook.Meadow, NoteVoice.Chime, 15, .12f,
                Draws.Butterfly | Draws.Rabbit, false,
                Grow(GrowKind.Flower, .75f, .7f, 1.05f, BrushTint.Lavender, .2f), Tinted(Grow(GrowKind.Bush, .06f, .8f, 1.3f), BrushTint.Sky),
                Grass(.15f, .15f)),
            Make("reed-bank", "Reed bank", "flower", GroundLook.Meadow, NoteVoice.Plop, 10, .3f,
                Draws.Duck | Draws.Firefly, false,
                Grass(1f, 1f), Tinted(Grow(GrowKind.Fern, .55f, 1.4f, 2f), BrushTint.Gold),
                Grow(GrowKind.Flower, .2f, 1.2f, 1.5f, BrushTint.Rust, .8f), Rock(.06f, 3f, .2f, .6f, BrushTint.None)),
            Make("burnt-clearing", "Burnt clearing", "tree", GroundLook.Stones, NoteVoice.Bell, 5, .18f,
                Draws.Owl | Draws.Fox, false,
                Tinted(Pine(.6f, 3.6f, 4f, 10f, 9, 3), BrushTint.Char), Rock(.3f, 2.6f, .4f, 1.3f, BrushTint.Char),
                Tinted(Grow(GrowKind.Fern, .2f, .4f, .8f), BrushTint.Rust), Grass(-.6f, 0f)),
            Make("old-orchard", "Old orchard", "tree", GroundLook.Meadow, NoteVoice.Chime, 11, .17f,
                Draws.Deer | Draws.Songbird | Draws.Rabbit, true,
                Tinted(Pine(.9f, 5f, 5f, 7f, 10, 11), BrushTint.Moss), Tinted(Grow(GrowKind.Bush, .1f, .8f, 1.3f, 0), BrushTint.Gold),
                Grow(GrowKind.Flower, .2f, .4f, .65f, BrushTint.Snow, .7f), Grass(.35f, .1f)),
            Make("snow-firs", "Snow firs", "tree", GroundLook.Woods, NoteVoice.Bell, 13, .14f,
                Draws.Fox | Draws.Owl, true,
                Tinted(Pine(.6f, 3.6f, 7f, 16f, 0, 2, 4, 6, 8), BrushTint.Snow), Rock(.08f, 3f, .5f, 1.4f, BrushTint.Snow),
                Grass(-.5f, 0f)),
            Make("golden-field", "Golden field", "flower", GroundLook.Meadow, NoteVoice.Piano, 10, .2f,
                Draws.Deer | Draws.Butterfly, false,
                Grass(.8f, .45f), Grow(GrowKind.Flower, .6f, .6f, 1f, BrushTint.Gold, .5f),
                Tinted(Grow(GrowKind.Bush, .1f, .9f, 1.7f, 2), BrushTint.Gold)),
            Make("fern-hollow", "Fern hollow", "tree", GroundLook.Woods, NoteVoice.Chime, 8, .16f,
                Draws.Squirrel | Draws.Firefly | Draws.Owl, true,
                Grow(GrowKind.Fern, .95f, 1.2f, 2f), Pine(.4f, 5f, 12f, 20f, 1, 3, 5),
                Rock(.06f, 3f, .4f, 1f, BrushTint.Moss), Grass(-.4f, 0f)),
            Make("giants-marbles", "Giant's marbles", "stones", GroundLook.Stones, NoteVoice.Plop, 2, .32f,
                Draws.Fox, false,
                Boulders(.65f, 5f, 2.2f, 4f), Rock(.25f, 1.9f, .2f, .6f, BrushTint.None),
                Tinted(Grow(GrowKind.Fern, .15f, .6f, 1f), BrushTint.Gold)),
            Make("rose-thicket", "Rose thicket", "flower", GroundLook.Meadow, NoteVoice.Chime, 17, .12f,
                Draws.Songbird | Draws.Rabbit | Draws.Butterfly, false,
                Tinted(Grow(GrowKind.Bush, .5f, 1f, 2.4f, 0), BrushTint.Rose),
                Grow(GrowKind.Flower, .3f, .5f, .9f, BrushTint.Rose, .6f), Grass(.2f, .12f)),
            Make("autumn-edge", "Autumn edge", "tree", GroundLook.Woods, NoteVoice.Piano, 6, .2f,
                Draws.Fox | Draws.Deer | Draws.Squirrel, true,
                Tinted(Pine(.45f, 4f, 6f, 9f, 10, 11), BrushTint.Rust), Tinted(Grow(GrowKind.Bush, .3f, 1f, 2.2f, 2), BrushTint.Gold),
                Tinted(Grow(GrowKind.Fern, .25f, .5f, 1f), BrushTint.Rust), Grass(.1f, .15f))
        };

        private static BrushRecipe Make(string id, string name, string icon, GroundLook ground, NoteVoice voice, int step,
            float volume, Draws animals, bool woods, params Growth[] grows) => new BrushRecipe
        {
            Id = "wb-" + id, Name = name, Maker = "Wildbrush", Icon = icon, Ground = ground, Voice = voice, Step = step,
            Volume = volume, Attracts = animals, Woods = woods, Grows = grows
        };

        private static Growth Grow(GrowKind kind, float density, float least, float most,
            BrushTint tint = BrushTint.None, float clump = 0f) =>
            new Growth(kind, density) { SizeMin = least, SizeMax = most, Tint = tint, Clump = clump };

        private static Growth Grow(GrowKind kind, float density, float least, float most, int look)
        {
            Growth g = Grow(kind, density, least, most);
            g.Looks = new[] { look };
            return g;
        }

        private static Growth Pine(float density, float spacing, float least, float most, params int[] looks) =>
            new Growth(GrowKind.Pine, density) { Spacing = spacing, SizeMin = least, SizeMax = most, Looks = looks };

        private static Growth Rock(float density, float spacing, float least, float most, BrushTint tint) =>
            new Growth(GrowKind.Rock, density)
            {
                Spacing = spacing, SizeMin = least, SizeMax = most, BigMin = most, BigMax = Math.Min(4f, most * 1.4f), Tint = tint
            };

        private static Growth Boulders(float density, float spacing, float least, float most) =>
            new Growth(GrowKind.Rock, density) { Spacing = spacing, SizeMin = least, SizeMax = most, BigMin = 3f, BigMax = 4f };

        private static Growth Grass(float density, float taller) => new Growth(GrowKind.Grass, density) { Taller = taller };

        private static Growth Tinted(Growth g, BrushTint tint)
        {
            g.Tint = tint;
            return g;
        }
    }
}
