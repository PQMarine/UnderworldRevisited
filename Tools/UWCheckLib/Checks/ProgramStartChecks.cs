using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE START LINT: only UWProgramStart is called by the engine at the program's start, once for each of its three moments.
    /// A class that starts itself would run in an order nobody wrote down. The one exception are the test runs, which the game
    /// does not know: they hand themselves in between the first two moments. Comments and strings are left out.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const string ProgramStartFile = "UWProgramStart.cs";

        private static readonly Regex s_selfStart = new Regex(@"\bRuntimeInitializeOnLoadMethod\b(?:\s*\(\s*(?:\w+\s*\.\s*)*(\w+)\s*\))?", RegexOptions.Compiled);

        private static void CheckProgramStart()
        {
            Check.Group("Start lint (only UWProgramStart starts by itself)");

            string root = CheckContext.ProjectRoot;
            string scripts = root != null ? Path.Combine(root, "Assets", "UWScripts") : null;

            if (scripts == null || !Directory.Exists(scripts))
            {
                Check.Pass("start", "no source tree here, nothing to check");

                return;
            }

            SortedSet<string> moments = new SortedSet<string>(StringComparer.Ordinal);
            SortedSet<string> elsewhere = new SortedSet<string>(StringComparer.Ordinal);
            int starts = 0;

            foreach (string path in Directory.GetFiles(Path.Combine(root, "Assets"), "*.cs", SearchOption.AllDirectories))
            {
                foreach (Match start in s_selfStart.Matches(LintStripCommentsAndStrings(File.ReadAllText(path))))
                {
                    if (Path.GetFileName(path) != ProgramStartFile)
                    {
                        elsewhere.Add(Path.GetFileName(path) + " " + start.Groups[1].Value);

                        continue;
                    }

                    starts++;
                    moments.Add(start.Groups[1].Value);
                }
            }

            Check.Str("start: the moments of " + ProgramStartFile, starts + ": " + string.Join(", ", moments),
                "3: AfterSceneLoad, BeforeSceneLoad, SubsystemRegistration");
            Check.Str("start: classes that start themselves", string.Join(", ", elsewhere), "UWTestRuns.cs AfterAssembliesLoaded");
        }
    }
}
