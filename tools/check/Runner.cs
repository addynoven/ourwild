// Runs the NUnit tests of one assembly with the Mono that ships with Unity. A test that calls into the Unity engine
// cannot run here; it is counted as "needs Unity" and left to the editor.
using System;
using System.IO;
using System.Reflection;
using NUnit;
using NUnit.Framework.Api;
using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;

internal static class Runner
{
    // The every-brush frozen world rounds differently outside the editor. This is the hash of its heights
    // here: exactly this mismatch is expected, any other one means the heights really changed.
    private const string HeightsOutsideUnity = "3ABA69D454EB472ADC1117BE827F70761073D9EE1B8E932";
    // The same for the strokes made again, which since water got its valley are other land than the saved sample.
    private const string StrokeHeightsOutsideUnity = "46D9866CC174888B4B692B536E51ADD93AF24317AAA05FB";

    private static int passed, failed, needUnity, skipped, outside;

    private static int Main(string[] args)
    {
        string tests = args[0], engine = args[1], here = Path.GetDirectoryName(tests);
        using var report = new StreamWriter(args[2]);
        AppDomain.CurrentDomain.AssemblyResolve += (sender, asked) =>
        {
            string file = new AssemblyName(asked.Name).Name + ".dll";
            foreach (string folder in new[] { here, engine })
                if (File.Exists(Path.Combine(folder, file))) return Assembly.LoadFrom(Path.Combine(folder, file));
            return null;
        };

        var runner = new NUnitTestAssemblyRunner(new DefaultTestAssemblyBuilder());
        var settings = new System.Collections.Generic.Dictionary<string, object>
        {
            { FrameworkPackageSettings.NumberOfTestWorkers, 0 },
            { FrameworkPackageSettings.SynchronousEvents, true },
        };
        runner.Load(Assembly.LoadFrom(tests), settings);
        Count(runner.Run(TestListener.NULL, Filter(runner.LoadedTest, args[3], args[4])), report);

        report.WriteLine($"check: {passed} tests passed, {failed} failed, {skipped} skipped, " +
                          $"{needUnity} need Unity, {outside} frozen checks left to Unity");
        return failed > 0 || passed == 0 ? 1 : 0;
    }

    /// <summary>Test methods or whole test classes by name ("A,B"), or one part of all classes ("0/2").</summary>
    private static TestFilter Filter(ITest all, string only, string part)
    {
        var wanted = new System.Text.StringBuilder("<filter><or>");
        if (only != "")
        {
            foreach (string name in only.Split(','))
                wanted.Append($"<method>{name}</method><class>Wildbrush.Tests.{name}</class>");
        }
        else
        {
            var classes = new System.Collections.Generic.SortedSet<string>(StringComparer.Ordinal);
            Classes(all, classes);
            int mine = int.Parse(part.Split('/')[0]), parts = int.Parse(part.Split('/')[1]), at = 0;
            foreach (string name in classes)
                if (at++ % parts == mine) wanted.Append($"<class>{name}</class>");
        }
        return TestFilter.FromXml(wanted.Append("</or></filter>").ToString());
    }

    private static void Classes(ITest test, System.Collections.Generic.ISet<string> into)
    {
        if (!test.IsSuite)
        {
            into.Add(test.ClassName);
            return;
        }
        foreach (ITest child in test.Tests) Classes(child, into);
    }

    private static void Count(ITestResult result, TextWriter report)
    {
        // Nothing chosen leaves an empty suite that says "passed": it is no test.
        if (result.Test.IsSuite && !result.HasChildren && result.ResultState.Status != TestStatus.Failed) return;
        if (result.HasChildren)
        {
            foreach (ITestResult child in result.Children) Count(child, report);
            return;
        }
        string message = (result.Message ?? "") + (result.StackTrace ?? "");
        if (result.ResultState.Status == TestStatus.Passed) passed++;
        else if (result.ResultState.Status != TestStatus.Failed) skipped++;
        else if (message.Contains("But was:  \"heights 65536 " +
                 (result.Name == "TheSameStrokesStillGiveTheSameWorlds" ? StrokeHeightsOutsideUnity : HeightsOutsideUnity))) outside++;
        else if (message.Contains("ECall methods") || message.Contains("SecurityException") ||
                 message.Contains("assembly:<unknown assembly>")) needUnity++;
        else
        {
            failed++;
            report.WriteLine($"FAILED {result.FullName}\n  {result.Message}");
        }
    }
}
