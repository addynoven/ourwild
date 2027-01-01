using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wildbrush.Studio
{
    /// <summary>Where the time of a frame goes, for runs that measure it (<c>-cost</c>). Off, it costs one comparison.</summary>
    public static class Cost
    {
        private sealed class One
        {
            public double Now, Was, All, Worst;
        }

        public static bool On { get; private set; }

        private static readonly Dictionary<string, One> all = new Dictionary<string, One>();
        private static readonly FrameTiming[] timing = new FrameTiming[1];
        private static int frames;
        private static long drawing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Ask()
        {
            On = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-cost") >= 0;
            if (!On) return;
            Wildbrush.Land.LandCost.Report = Stop;
            RenderPipelineManager.beginContextRendering += (context, cameras) => drawing = Stopwatch.GetTimestamp();
            RenderPipelineManager.endContextRendering += (context, cameras) => Stop("= drawing, handed over by the main thread", drawing);
        }

        public static long Start() => On ? Stopwatch.GetTimestamp() : 0L;

        public static void Stop(string name, long from)
        {
            if (On) Add(name, (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency);
        }

        private static void Add(string name, double ms)
        {
            if (!all.TryGetValue(name, out One one)) all[name] = one = new One();
            one.Now += ms;
        }

        /// <summary>Once in every frame.</summary>
        public static void Frame()
        {
            if (!On) return;
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timing) > 0)
            {
                Add("== frame, main thread", timing[0].cpuMainThreadFrameTime);
                Add("== frame, render thread", timing[0].cpuRenderThreadFrameTime);
                Add("== frame, graphics card", timing[0].gpuFrameTime);
            }
            frames++;
            foreach (One one in all.Values)
            {
                one.All += one.Now;
                if (one.Now > one.Worst) one.Worst = one.Now;
                one.Was = one.Now;
                one.Now = 0;
            }
        }

        /// <summary>What was dear just now, in this frame or the one before: five names at most, over a millisecond.</summary>
        public static string Dear()
        {
            var sorted = new List<(double ms, string name)>();
            foreach (KeyValuePair<string, One> one in all)
            {
                double ms = System.Math.Max(one.Value.Now, one.Value.Was);
                if (ms >= 1) sorted.Add((ms, one.Key));
            }
            sorted.Sort((a, b) => b.ms.CompareTo(a.ms));
            var words = new List<string>();
            for (int i = 0; i < sorted.Count && i < 5; i++) words.Add(sorted[i].name.TrimStart('=', ' ') + " " + sorted[i].ms.ToString("F0", CultureInfo.InvariantCulture));
            return string.Join(", ", words);
        }

        /// <summary>The dearest first, those under a hundredth of a millisecond left out.</summary>
        public static List<string> Lines()
        {
            var sorted = new List<KeyValuePair<string, One>>(all);
            sorted.Sort((a, b) => b.Value.All.CompareTo(a.Value.All));
            var lines = new List<string>();
            foreach (KeyValuePair<string, One> one in sorted)
                if (frames > 0 && (one.Value.All / frames >= .01 || one.Value.Worst > 5))
                    lines.Add(string.Format(CultureInfo.InvariantCulture, "cost {0}: {1:F2} ms a frame, worst {2:F1}", one.Key, one.Value.All / frames, one.Value.Worst));
            return lines;
        }
    }
}
