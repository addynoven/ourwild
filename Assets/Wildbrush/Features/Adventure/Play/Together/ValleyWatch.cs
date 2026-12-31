using System.IO;
using UnityEngine;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// What the pages still have to do once their sheet is shut: keep one's own adventure out of a new valley's way,
    /// and go back to the title when the valley is left or over.
    /// </summary>
    internal sealed class ValleyWatch : MonoBehaviour
    {
        /// <summary>Longer than a leader's last save may take (docs/adventure-valley.md: 2 seconds).</summary>
        private const float LongestLeave = 3f;

        private static ValleyWatch one;
        private StudioScreen studio;
        private bool sharing, leaving, inside;
        private float since;

        /// <summary>Where an adventure goes on once it is a valley. One's own file is not written after that.</summary>
        public static string Copy => Path.Combine(Path.GetDirectoryName(StartPage.Kept), "adventure-shared.wild");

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

        public static void Share(StudioScreen studio, string name)
        {
            ValleyWatch watch = On(studio);
            watch.sharing = true;
            watch.leaving = false;
            watch.since = 0f;
            Valley.Share(name, ValleyPageRules.TitleOf(name));
        }

        /// <summary>Saves, goes, and the title is there again.</summary>
        public static void Leave(StudioScreen studio)
        {
            ValleyWatch watch = On(studio);
            watch.sharing = watch.inside = false;
            watch.leaving = true;
            watch.since = 0f;
            Valley.Leave();
        }

        /// <summary>One is in a valley and walking: should it end, the title says why.</summary>
        public static void Inside(StudioScreen studio) => On(studio).inside = true;

        private void Update()
        {
            ValleyPhase phase = Valley.Phase;
            since += Time.unscaledDeltaTime;
            if (studio.Adventure == null)
            {
                sharing = leaving = inside = false;
                return;
            }
            if (sharing)
            {
                if (phase == ValleyPhase.Playing)
                {
                    sharing = false;
                    // Only while it is still one's own file that would be written.
                    studio.KeepAdventureIn(StartPage.Kept, Copy);
                }
                else if (phase == ValleyPhase.Over || phase == ValleyPhase.None && since > 1f) sharing = false;
            }
            if (leaving && (phase == ValleyPhase.None || phase == ValleyPhase.Over || since > LongestLeave))
            {
                leaving = false;
                TogetherPage.ToStart(studio, "You left the valley.");
            }
            else if (inside && phase == ValleyPhase.Over && !string.IsNullOrEmpty(Valley.Why))
            {
                inside = false;
                TogetherPage.ToStart(studio, ValleyPageRules.Why(Valley.Why));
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
