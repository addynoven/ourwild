using System.IO;
using UnityEngine;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// What the pages still have to do once their sheet is shut: go back to the title when the valley is left or over.
    /// </summary>
    internal sealed class ValleyWatch : MonoBehaviour
    {
        /// <summary>Longer than a leader's last save may take (docs/adventure-valley.md: 2 seconds).</summary>
        private const float LongestLeave = 3f;

        private static ValleyWatch one;
        private StudioScreen studio;
        private bool leaving, inside;
        private float since;

        /// <summary>Where the land of a new valley begins: never one's own adventure's file.</summary>
        public static string NewLand => Path.Combine(Application.temporaryCachePath, "valley-new.wild");

        private static ValleyWatch On(StudioScreen studio)
        {
            if (one == null)
            {
                one = new GameObject("Valley watch").AddComponent<ValleyWatch>();
                DontDestroyOnLoad(one.gameObject);
            }
            one.studio = studio;
            return one;
        }

        /// <summary>Saves, goes, and the title is there again.</summary>
        public static void Leave(StudioScreen studio)
        {
            ValleyWatch watch = On(studio);
            watch.inside = false;
            watch.leaving = true;
            watch.since = 0f;
            Valley.Leave();
        }

        /// <summary>One is in a valley and walking: should it end, the title says why.</summary>
        public static void Inside(StudioScreen studio) => On(studio).inside = true;

        /// <summary>End the friend's valley, or whatever stands, and show the start page with a word why.</summary>
        public static void ToStart(StudioScreen studio, string why)
        {
            Valley.Leave();
            // Quiet: the friend's valley leaves no picture beside one's own adventures.
            bool quiet = studio.Quiet;
            studio.Quiet = true;
            studio.EndAdventure();
            studio.Quiet = quiet;
            TitleScreen.Open(studio).Say(why);
        }

        private void Update()
        {
            ValleyPhase phase = Valley.Phase;
            since += Time.unscaledDeltaTime;
            if (studio.Adventure == null)
            {
                leaving = inside = false;
                return;
            }
            if (leaving && (phase == ValleyPhase.None || phase == ValleyPhase.Over || since > LongestLeave))
            {
                leaving = false;
                ToStart(studio, "You left the valley.");
            }
            else if (inside && phase == ValleyPhase.Over && !string.IsNullOrEmpty(Valley.Why))
            {
                inside = false;
                ToStart(studio, ValleyPageRules.Why(Valley.Why));
            }
        }
    }

    /// <summary>The small quiet word at the edge while the line is lost.</summary>
    internal sealed class ValleyWord : Part
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join() => Parts.Add("valleyword", 95, () => new ValleyWord());

        public override void Tick(float step)
        {
            if (Valley.Phase == ValleyPhase.Playing) ValleyWatch.Inside(Play.Studio);
        }

        public override void Draw()
        {
            if (Valley.Phase != ValleyPhase.Lost) return;
            float u = Paper.Unit;
            Ui.Label(new Rect(Screen.width - 236f * u, Screen.height * .5f, 220f * u, 26f * u), "no connection", 18f * u,
                new Color(Ui.Cream.r, Ui.Cream.g, Ui.Cream.b, .75f), TextAnchor.MiddleRight);
        }
    }
}
