using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE UNITY TIME LINT: Unity is no rule clock (one session clock on the original's pattern), so every read of Unity's
    /// time in Assets/UWScripts is counted per file and kind and pinned in Pins/unity-time.txt:
    ///
    ///   time, deltaTime, unscaledTime, unscaledDeltaTime, realtimeSinceStartup (and AsDouble), timeScale, the fixed
    ///   and smooth variants, and a new WaitForSeconds or WaitForSecondsRealtime.
    ///
    /// Time.frameCount is not counted: it is no time, the screens use it to tell "this frame" from the last.
    ///
    /// THE FILES ARE SORTED BY WHAT THEIR READS DECIDE: RULE files, where a read decides a wait, a duration or a pace of
    /// the game (some of their reads are drawing - the file is the unit here); UNCLEAR files, where a fade or a hold
    /// decides when something of the game happens; the rest is drawing and input. The rule reads belong on the session
    /// clock: the rule files' count falls step by step, and a file that has none left is taken off the list here.
    ///
    /// The pin is an allow-list of the existing sites and only stops new ones: a count that grows, or a file and kind that
    /// is new, fails; a count that falls fails too until it is recorded again (--only UnityTime --record), so the list
    /// stays exact. A new read in a drawing file is fine - it is recorded and the pin file's diff shows it to the review.
    /// Comments and strings are left out of the count.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const string UnityScriptsFolder = "Assets/UWScripts";

        private static readonly Regex s_unityTimeRead = new Regex(
            @"\bTime\s*\.\s*(time|timeAsDouble|deltaTime|smoothDeltaTime|unscaledTime|unscaledTimeAsDouble|unscaledDeltaTime|"
            + @"realtimeSinceStartup|realtimeSinceStartupAsDouble|fixedTime|fixedDeltaTime|fixedUnscaledTime|fixedUnscaledDeltaTime|"
            + @"timeSinceLevelLoad|timeScale)\b", RegexOptions.Compiled);

        private static readonly Regex s_unityTimeWait = new Regex(@"\bnew\s+(WaitForSeconds|WaitForSecondsRealtime)\s*\(", RegexOptions.Compiled);

        /// <summary>The files where a read of Unity's time decides a wait, a duration or a pace of the game.</summary>
        private static readonly string[] s_unityTimeRuleFiles =
        {
            "UWSessionClockFeed.cs",   // THE ONE CONVERSION: the frame's real time to the session clock - it stays
        };

        /// <summary>The files where a fade, a hold or a repeat on Unity's time decides when something of the game
        /// happens - to be sorted into rule or drawing when their step comes.</summary>
        private static readonly string[] s_unityTimeUnclearFiles =
        {
            "UWConversationScreen.cs",      // when the talk closes and the hold ends
            "UWPlayerInput.cs",             // the easy step's repeat, each step 64 ticks of world
            "UWRoamingSight.cs",            // the eye's move, its tile counts for the second game's timers
        };

        private static void CheckUnityTime(CheckContext context)
        {
            Check.Group("Unity time lint (every read of Unity's time in the scripts, pinned; the rule files' reads are phase E's)");

            string root = CheckContext.ProjectRoot;
            string scripts = root != null ? Path.Combine(root, UnityScriptsFolder.Replace('/', Path.DirectorySeparatorChar)) : null;

            if (scripts == null || !Directory.Exists(scripts))
            {
                Check.Pass("unity time", "no source tree here, nothing to check");

                return;
            }

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, int> totals = new Dictionary<string, int>(StringComparer.Ordinal);
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            string[] files = Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories);

            Array.Sort(files, StringComparer.Ordinal);

            foreach (string path in files)
            {
                string relative = Path.GetRelativePath(root, path).Replace('\\', '/');
                string code = LintStripCommentsAndStrings(File.ReadAllText(path));
                SortedDictionary<string, int> counts = new SortedDictionary<string, int>(StringComparer.Ordinal);

                foreach (Match match in s_unityTimeRead.Matches(code))
                    counts[match.Groups[1].Value] = (counts.TryGetValue(match.Groups[1].Value, out int had) ? had : 0) + 1;

                foreach (Match match in s_unityTimeWait.Matches(code))
                    counts[match.Groups[1].Value] = (counts.TryGetValue(match.Groups[1].Value, out int had) ? had : 0) + 1;

                seen.Add(Path.GetFileName(path));

                string sort = UnityTimeSortOf(relative);

                foreach (KeyValuePair<string, int> count in counts)
                {
                    now[relative + " | " + count.Key] = count.Value.ToString();
                    totals[sort] = (totals.TryGetValue(sort, out int sum) ? sum : 0) + count.Value;
                }
            }

            Check.Pass("unity time: script files read", files.Length.ToString());

            // The lists name files that exist and that still read the time: one that moved or has no read left is
            // taken off, so the lists say what is left to do.
            foreach (string named in UnityTimeNamedFiles())
            {
                bool reads = false;

                foreach (string key in now.Keys)
                    if (key.StartsWith(UnityScriptsFolder + "/", StringComparison.Ordinal) && UnityTimeFileOf(key) == named)
                        reads = true;

                if (!seen.Contains(named))
                    Check.Fail("unity time: " + named, "is on the lint's list but not in " + UnityScriptsFolder);
                else if (!reads)
                    Check.Fail("unity time: " + named, "is on the lint's list but reads Unity's time no longer - take it off");
            }

            foreach (string sort in new[] { "rule", "unclear", "drawing and input" })
                Check.Pass("unity time: reads in " + sort + " files", (totals.TryGetValue(sort, out int total) ? total : 0).ToString());

            // The family of a line is its file's sort, so the pass lines read "rule: 21 as pinned".
            ComparePins(context, "unity-time.txt", "unity time", now, key => UnityTimeSortOf(key));
        }

        private static IEnumerable<string> UnityTimeNamedFiles()
        {
            foreach (string file in s_unityTimeRuleFiles)
                yield return file;

            foreach (string file in s_unityTimeUnclearFiles)
                yield return file;
        }

        /// <summary>The file's name of a pin key ("Assets/UWScripts/X.cs | kind") or of a path.</summary>
        private static string UnityTimeFileOf(string keyOrPath)
        {
            int bar = keyOrPath.IndexOf(" | ", StringComparison.Ordinal);
            string path = bar > 0 ? keyOrPath.Substring(0, bar) : keyOrPath;

            return path.Substring(path.LastIndexOf('/') + 1);
        }

        private static string UnityTimeSortOf(string keyOrPath)
        {
            string file = UnityTimeFileOf(keyOrPath);

            if (Array.IndexOf(s_unityTimeRuleFiles, file) >= 0)
                return "rule";

            if (Array.IndexOf(s_unityTimeUnclearFiles, file) >= 0)
                return "unclear";

            return "drawing and input";
        }
    }
}
