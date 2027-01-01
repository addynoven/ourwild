using System.Collections.Generic;
using Wildbrush.Scenery;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// <see cref="DeadCut"/>'s tables for the PC's finer trunks (tools/models/finetrees prints them), which stand
    /// up to 20 cm in or out of today's in places. Measured like today's: every 5 degrees at the cut.
    /// </summary>
    internal static class DeadCutFine
    {
        internal static readonly Dictionary<string, float[]> Barks = new Dictionary<string, float[]>
        {
            ["PineTallA"] = new[]
            {
                .67f, .65f, .63f, .62f, .62f, .63f, .65f, .64f, .64f, .65f, .67f, .70f, .72f, .68f, .66f, .64f, .62f, .61f,
                .61f, .61f, .62f, .62f, .64f, .65f, .68f, .73f, .80f, .83f, .71f, .62f, .58f, .58f, .59f, .60f, .59f, .59f,
                .59f, .62f, .66f, .71f, .69f, .68f, .67f, .64f, .61f, .59f, .59f, .60f, .61f, .60f, .59f, .58f, .61f, .66f,
                .73f, .73f, .70f, .69f, .67f, .65f, .64f, .62f, .60f, .59f, .60f, .62f, .64f, .69f, .75f, .84f, .79f, .72f
            },
            ["PineTallB"] = new[]
            {
                .56f, .53f, .53f, .53f, .53f, .54f, .55f, .57f, .59f, .61f, .62f, .61f, .61f, .59f, .58f, .56f, .55f, .54f,
                .54f, .54f, .55f, .55f, .56f, .58f, .59f, .60f, .61f, .58f, .54f, .51f, .50f, .51f, .51f, .51f, .50f, .50f,
                .53f, .57f, .63f, .64f, .58f, .53f, .51f, .49f, .48f, .48f, .48f, .49f, .50f, .49f, .48f, .47f, .49f, .52f,
                .56f, .55f, .52f, .50f, .49f, .50f, .51f, .51f, .49f, .48f, .48f, .51f, .54f, .58f, .60f, .64f, .64f, .59f
            },
            ["PineTallC"] = new[]
            {
                .57f, .56f, .56f, .58f, .62f, .67f, .68f, .63f, .59f, .56f, .54f, .53f, .53f, .53f, .54f, .55f, .55f, .55f,
                .56f, .61f, .67f, .73f, .64f, .57f, .51f, .52f, .54f, .56f, .55f, .53f, .52f, .52f, .54f, .57f, .59f, .60f,
                .62f, .62f, .60f, .58f, .57f, .56f, .55f, .55f, .56f, .56f, .59f, .63f, .69f, .71f, .70f, .70f, .67f, .63f,
                .60f, .59f, .58f, .58f, .59f, .60f, .62f, .63f, .66f, .68f, .66f, .66f, .64f, .61f, .58f, .57f, .57f, .58f
            },
            ["PineThin"] = new[]
            {
                .32f, .32f, .32f, .32f, .31f, .32f, .32f, .31f, .31f, .31f, .31f, .30f, .30f, .31f, .32f, .34f, .35f, .34f,
                .34f, .33f, .33f, .33f, .34f, .33f, .33f, .33f, .34f, .35f, .36f, .36f, .35f, .35f, .35f, .36f, .36f, .36f,
                .36f, .36f, .36f, .37f, .36f, .36f, .36f, .37f, .38f, .39f, .38f, .37f, .37f, .35f, .35f, .34f, .35f, .35f,
                .35f, .35f, .35f, .35f, .36f, .37f, .35f, .33f, .31f, .32f, .32f, .33f, .33f, .32f, .32f, .32f, .32f, .32f
            },
            ["PineYoungA"] = new[]
            {
                .08f, .08f, .07f, .07f, .07f, .07f, .07f, .08f, .08f, .08f, .08f, .08f, .08f, .08f, .09f, .09f, .09f, .09f,
                .09f, .09f, .09f, .09f, .09f, .09f, .10f, .10f, .10f, .10f, .11f, .10f, .10f, .10f, .10f, .10f, .10f, .10f,
                .10f, .10f, .10f, .10f, .10f, .10f, .10f, .10f, .10f, .10f, .10f, .09f, .09f, .09f, .09f, .09f, .09f, .09f,
                .09f, .09f, .09f, .09f, .08f, .08f, .08f, .08f, .07f, .07f, .08f, .08f, .08f, .08f, .08f, .08f, .08f, .08f
            },
            ["PineYoungB"] = new[]
            {
                .06f, .06f, .07f, .07f, .07f, .07f, .07f, .07f, .07f, .07f, .07f, .07f, .07f, .07f, .07f, .07f, .07f, .07f,
                .07f, .07f, .07f, .07f, .07f, .07f, .07f, .07f, .07f, .06f, .06f, .06f, .06f, .06f, .05f, .05f, .05f, .05f,
                .05f, .05f, .05f, .05f, .05f, .05f, .05f, .05f, .04f, .04f, .04f, .04f, .04f, .04f, .04f, .04f, .04f, .04f,
                .04f, .04f, .04f, .05f, .05f, .05f, .05f, .05f, .05f, .05f, .05f, .05f, .05f, .05f, .05f, .06f, .06f, .06f
            },
            ["Birch"] = new[]
            {
                .27f, .26f, .26f, .26f, .26f, .26f, .25f, .24f, .24f, .23f, .23f, .23f, .23f, .22f, .22f, .22f, .23f, .23f,
                .23f, .22f, .22f, .21f, .21f, .21f, .22f, .21f, .21f, .21f, .21f, .21f, .22f, .23f, .23f, .23f, .23f, .23f,
                .24f, .25f, .25f, .25f, .25f, .25f, .25f, .26f, .26f, .26f, .27f, .27f, .28f, .29f, .29f, .29f, .29f, .29f,
                .30f, .30f, .29f, .29f, .30f, .30f, .30f, .30f, .29f, .29f, .29f, .29f, .29f, .28f, .28f, .28f, .28f, .28f
            },
            ["Larch"] = new[]
            {
                .44f, .45f, .47f, .48f, .46f, .44f, .42f, .42f, .42f, .42f, .41f, .40f, .40f, .42f, .43f, .46f, .46f, .46f,
                .46f, .44f, .43f, .42f, .41f, .41f, .40f, .41f, .42f, .44f, .44f, .44f, .44f, .45f, .45f, .46f, .45f, .44f,
                .42f, .42f, .43f, .44f, .43f, .42f, .42f, .44f, .47f, .51f, .50f, .48f, .47f, .45f, .43f, .42f, .42f, .43f,
                .44f, .43f, .43f, .43f, .45f, .47f, .49f, .45f, .42f, .41f, .42f, .43f, .44f, .43f, .42f, .42f, .42f, .43f
            },
            ["PineBroken"] = new[]
            {
                .58f, .59f, .60f, .62f, .61f, .61f, .61f, .62f, .63f, .65f, .67f, .70f, .73f, .74f, .69f, .65f, .62f, .60f,
                .58f, .58f, .59f, .60f, .65f, .64f, .64f, .63f, .62f, .62f, .61f, .60f, .59f, .59f, .59f, .58f, .57f, .56f,
                .56f, .57f, .58f, .57f, .55f, .53f, .52f, .52f, .52f, .54f, .57f, .60f, .65f, .71f, .67f, .63f, .60f, .58f,
                .57f, .57f, .58f, .60f, .62f, .65f, .66f, .62f, .60f, .58f, .57f, .56f, .56f, .56f, .56f, .57f, .58f, .58f
            }
        };

        /// <summary>The finer trunk's table, or null while today's models are drawn. A tree without one of its
        /// own is the dead pine, as with today's.</summary>
        internal static float[] Of(string name) =>
            !FineModels.On ? null : Barks.TryGetValue(name ?? "", out float[] its) ? its : Barks["PineBroken"];
    }
}
