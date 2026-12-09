using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE UNITY TIME LINT (cleanup plan 2, phase E step E0, 2026-12-04): Unity is to be no rule clock (decision D20: one
    /// session clock on the original's pattern), so every read of Unity's time in Assets/UWScripts is counted per file
    /// and kind and pinned in Pins/unity-time.txt:
    ///
    ///   time, deltaTime, unscaledTime, unscaledDeltaTime, realtimeSinceStartup (and AsDouble), timeScale, the fixed
    ///   and smooth variants, and a new WaitForSeconds or WaitForSecondsRealtime.
    ///
    /// Time.frameCount is not counted: it is no time, the screens use it to tell "this frame" from the last.
    ///
    /// THE FILES ARE SORTED BY WHAT THEIR READS DECIDE, from the survey of 2026-12-04: RULE files, where a read decides a
    /// wait, a duration or a pace of the game (some of their reads are drawing - the file is the unit here); UNCLEAR
    /// files, where a fade or a hold decides when something of the game happens, to be sorted when their step comes; the
    /// rest is drawing and input. Phase E moves the rule reads onto the session clock: the rule files' count falls step
    /// by step, and a file that has none left is taken off the list here.
    ///
    /// It starts with today's sites as the allow-list and only stops new ones: a count that grows, or a file and kind
    /// that is new, fails; a count that falls fails too until it is recorded again (--only UnityTime --record), so the
    /// list stays exact. A new read in a drawing file is fine - it is recorded and the pin file's diff shows it to the
    /// review. Comments and strings are left out of the count.
    /// </summary>
    public static partial class SelfChecks
    {
        private const string UnityScriptsFolder = "Assets/UWScripts";

        private static readonly Regex msUnityTimeRead = new Regex(
            @"\bTime\s*\.\s*(time|timeAsDouble|deltaTime|smoothDeltaTime|unscaledTime|unscaledTimeAsDouble|unscaledDeltaTime|"
            + @"realtimeSinceStartup|realtimeSinceStartupAsDouble|fixedTime|fixedDeltaTime|fixedUnscaledTime|fixedUnscaledDeltaTime|"
            + @"timeSinceLevelLoad|timeScale)\b", RegexOptions.Compiled);

        private static readonly Regex msUnityTimeWait = new Regex(@"\bnew\s+(WaitForSeconds|WaitForSecondsRealtime)\s*\(", RegexOptions.Compiled);

        /// <summary>The files where a read of Unity's time decides a wait, a duration or a pace of the game.</summary>
        private static readonly string[] msUnityTimeRuleFiles =
        {
            "UWSessionClockFeed.cs",   // THE ONE CONVERSION (step E1a): the frame's real time to the session clock - it stays
        };

        /// <summary>The files where a fade, a hold or a repeat on Unity's time decides when something of the game
        /// happens - to be sorted into rule or drawing when their step comes.</summary>
        private static readonly string[] msUnityTimeUnclearFiles =
        {
            "UWConversationController.cs",  // when the talk closes and the hold ends
            "UWConversationScreenUw2.cs",   // the same in the second game
            "UWDeathUw2.cs",                // a pause before the main menu
            "UWHudPictures.cs",             // a flash holds the input
            "UWPlayerInput.cs",             // the easy step's repeat, each step 64 ticks of world
            "UWRoamingSight.cs",            // the eye's move, its tile counts for the second game's timers
            "UWScreenShake.cs",             // the shake's rounds, IsShaking feeds the noise rule
            "UWSleepUw2.cs",                // the fade decides when the wake or the teleport runs
        };

        private static void fCheckUnityTime(CheckContext pOContext)
        {
            Check.Group("Unity time lint (every read of Unity's time in the scripts, pinned; the rule files' reads are phase E's)");

            string lsRoot = CheckContext.ProjectRoot;
            string lsScripts = lsRoot != null ? Path.Combine(lsRoot, UnityScriptsFolder.Replace('/', Path.DirectorySeparatorChar)) : null;

            if (lsScripts == null || !Directory.Exists(lsScripts))
            {
                Check.Pass("unity time", "no source tree here, nothing to check");

                return;
            }

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, int> lOTotals = new Dictionary<string, int>(StringComparer.Ordinal);
            HashSet<string> lsSeen = new HashSet<string>(StringComparer.Ordinal);
            string[] lsFiles = Directory.GetFiles(lsScripts, "*.cs", SearchOption.AllDirectories);

            Array.Sort(lsFiles, StringComparer.Ordinal);

            foreach (string lsPath in lsFiles)
            {
                string lsRelative = Path.GetRelativePath(lsRoot, lsPath).Replace('\\', '/');
                string lsCode = fLintStripCommentsAndStrings(File.ReadAllText(lsPath));
                SortedDictionary<string, int> lOCounts = new SortedDictionary<string, int>(StringComparer.Ordinal);

                foreach (Match lOMatch in msUnityTimeRead.Matches(lsCode))
                    lOCounts[lOMatch.Groups[1].Value] = (lOCounts.TryGetValue(lOMatch.Groups[1].Value, out int liHad) ? liHad : 0) + 1;

                foreach (Match lOMatch in msUnityTimeWait.Matches(lsCode))
                    lOCounts[lOMatch.Groups[1].Value] = (lOCounts.TryGetValue(lOMatch.Groups[1].Value, out int liHad) ? liHad : 0) + 1;

                lsSeen.Add(Path.GetFileName(lsPath));

                string lsSort = fUnityTimeSortOf(lsRelative);

                foreach (KeyValuePair<string, int> lOCount in lOCounts)
                {
                    lONow[lsRelative + " | " + lOCount.Key] = lOCount.Value.ToString();
                    lOTotals[lsSort] = (lOTotals.TryGetValue(lsSort, out int liSum) ? liSum : 0) + lOCount.Value;
                }
            }

            Check.Pass("unity time: script files read", lsFiles.Length.ToString());

            // The lists name files that exist and that still read the time: one that moved or has no read left is
            // taken off, so the lists say what is left to do.
            foreach (string lsNamed in fUnityTimeNamedFiles())
            {
                bool lbReads = false;

                foreach (string lsKey in lONow.Keys)
                    if (lsKey.StartsWith(UnityScriptsFolder + "/", StringComparison.Ordinal) && fUnityTimeFileOf(lsKey) == lsNamed)
                        lbReads = true;

                if (!lsSeen.Contains(lsNamed))
                    Check.Fail("unity time: " + lsNamed, "is on the lint's list but not in " + UnityScriptsFolder);
                else if (!lbReads)
                    Check.Fail("unity time: " + lsNamed, "is on the lint's list but reads Unity's time no longer - take it off");
            }

            foreach (string lsSort in new[] { "rule", "unclear", "drawing and input" })
                Check.Pass("unity time: reads in " + lsSort + " files", (lOTotals.TryGetValue(lsSort, out int liTotal) ? liTotal : 0).ToString());

            // The family of a line is its file's sort, so the pass lines read "rule: 21 as pinned".
            fComparePins(pOContext, "unity-time.txt", "unity time", lONow, lsKey => fUnityTimeSortOf(lsKey));
        }

        private static IEnumerable<string> fUnityTimeNamedFiles()
        {
            foreach (string lsFile in msUnityTimeRuleFiles)
                yield return lsFile;

            foreach (string lsFile in msUnityTimeUnclearFiles)
                yield return lsFile;
        }

        /// <summary>The file's name of a pin key ("Assets/UWScripts/X.cs | kind") or of a path.</summary>
        private static string fUnityTimeFileOf(string psKeyOrPath)
        {
            int liBar = psKeyOrPath.IndexOf(" | ", StringComparison.Ordinal);
            string lsPath = liBar > 0 ? psKeyOrPath.Substring(0, liBar) : psKeyOrPath;

            return lsPath.Substring(lsPath.LastIndexOf('/') + 1);
        }

        private static string fUnityTimeSortOf(string psKeyOrPath)
        {
            string lsFile = fUnityTimeFileOf(psKeyOrPath);

            if (Array.IndexOf(msUnityTimeRuleFiles, lsFile) >= 0)
                return "rule";

            if (Array.IndexOf(msUnityTimeUnclearFiles, lsFile) >= 0)
                return "unclear";

            return "drawing and input";
        }
    }
}
