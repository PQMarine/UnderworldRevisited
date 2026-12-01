using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE DETERMINISM LINT (cleanup plan 2, phase A step 4, 2026-11-28): the engine-free core (Assets/UWDataImport) must
    /// give the same result on every machine and in the coming C++ twin, so these constructs are counted per file and
    /// pinned in Pins/determinism.txt:
    ///
    ///   round          Math.Round / MathF.Round - banker's rounding by default; UWRounding names the rule instead (and is
    ///                  the one file left out of this count, since phase C step 1)
    ///   float math     Math(F).Sin, Cos, Tan, Atan, Atan2, Pow, Sqrt, Exp, Log - the original uses integer tables
    ///   dictionary     foreach over a Dictionary or HashSet (or its Keys, Values) declared in the same file - its order
    ///                  is the runtime's, not the data's
    ///   sort comparer  .Sort( with an argument - List.Sort is not stable, equal keys may come out in any order
    ///   system random  new Random( / new System.Random( - the runtime's algorithm; UWSessionRandom is the original's
    ///   next double    .NextDouble( - a float draw no original roll makes
    ///
    /// It starts with today's sites as the allow-list and only stops new ones: a count that grows, or a file and kind
    /// that is new, fails. A count that falls fails too until it is recorded again (--only Determinism --record), so the
    /// list stays exact; phase C empties it. Comments and strings are left out of the count. A heuristic, not a
    /// parser: a site it cannot see (a dictionary passed in from another file) stays the review's.
    /// </summary>
    public static partial class SelfChecks
    {
        private static readonly (string Kind, Regex Pattern)[] msLintPatterns =
        {
            ("round", new Regex(@"\bMath[F]?\s*\.\s*Round\s*\(", RegexOptions.Compiled)),
            ("float math", new Regex(@"\bMath[F]?\s*\.\s*(Sin|Cos|Tan|Atan|Atan2|Pow|Sqrt|Exp|Log)\s*\(", RegexOptions.Compiled)),
            ("sort comparer", new Regex(@"\.\s*Sort\s*\(\s*[^)\s]", RegexOptions.Compiled)),
            ("system random", new Regex(@"\bnew\s+(System\s*\.\s*)?Random\s*\(", RegexOptions.Compiled)),
            ("next double", new Regex(@"\.\s*NextDouble\s*\(", RegexOptions.Compiled)),
        };

        /// <summary>A field, a local or a parameter declared as a Dictionary or a HashSet: its name.</summary>
        private static readonly Regex msLintUnorderedDeclaration = new Regex(
            @"\b(?:Sorted)?(?:Dictionary|HashSet|ConcurrentDictionary)\s*<(?:[^<>]|<[^<>]*>)*>\s+(\w+)\s*[;=,)]", RegexOptions.Compiled);

        private static readonly Regex msLintForeach = new Regex(@"\bforeach\s*\([^)]*?\bin\s+(?:this\.)?(\w+)(?:\s*\.\s*(?:Keys|Values))?\s*\)",
            RegexOptions.Compiled);

        private static void fCheckDeterminism(CheckContext pOContext)
        {
            Check.Group("Determinism lint (the core's rounding, float math, unordered loops, sorts and generators, pinned)");

            string lsRoot = CheckContext.ProjectRoot;

            if (lsRoot == null)
            {
                Check.Pass("determinism", "no source tree here, nothing to check");

                return;
            }

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);
            int liFiles = 0;

            // THE RULES ONLY (cleanup plan 2, phase C step 7): the files of Core/Rules/UWRules.csproj, the set a C++ twin
            // mirrors; sound, art, installation and the UI models are not counted.
            foreach (string lsRelative in RulesFiles(out _))
            {
                string lsPath = Path.Combine(lsRoot, lsRelative);
                string lsCode = fLintStripCommentsAndStrings(File.ReadAllText(lsPath));
                Dictionary<string, int> lOCounts = fLintCount(lsCode);

                liFiles++;

                // UWRounding is where the rounding rules are named, the one place Math.Round belongs (phase C step 1).
                if (Path.GetFileName(lsPath) == "UWRounding.cs")
                    lOCounts.Remove("round");

                foreach (KeyValuePair<string, int> lOCount in lOCounts)
                    if (lOCount.Value > 0)
                        lONow[lsRelative + " | " + lOCount.Key] = lOCount.Value.ToString();
            }

            Check.Pass("determinism: core files read", liFiles.ToString());

            // The family of a line is its kind, so the pass lines read "round: 12 as pinned".
            fComparePins(pOContext, "determinism.txt", "determinism", lONow,
                lsKey => lsKey.Substring(lsKey.IndexOf(" | ", StringComparison.Ordinal) + 3));
        }

        /// <summary>The kinds counted in one file (comments and strings already gone).</summary>
        private static Dictionary<string, int> fLintCount(string psCode)
        {
            Dictionary<string, int> lOCounts = new Dictionary<string, int>(StringComparer.Ordinal);

            foreach ((string lsKind, Regex lOPattern) in msLintPatterns)
                lOCounts[lsKind] = lOPattern.Matches(psCode).Count;

            HashSet<string> lOUnordered = new HashSet<string>(StringComparer.Ordinal);

            foreach (Match lOMatch in msLintUnorderedDeclaration.Matches(psCode))
                if (!lOMatch.Value.StartsWith("Sorted", StringComparison.Ordinal))
                    lOUnordered.Add(lOMatch.Groups[1].Value);

            int liLoops = 0;

            foreach (Match lOMatch in msLintForeach.Matches(psCode))
                if (lOUnordered.Contains(lOMatch.Groups[1].Value))
                    liLoops++;

            lOCounts["dictionary"] = liLoops;

            return lOCounts;
        }

        /// <summary>The code without // and /* */ comments and without the contents of string and char literals (verbatim
        /// and interpolated strings included, roughly), so a word in a comment or a message is not counted.</summary>
        private static string fLintStripCommentsAndStrings(string psCode)
        {
            StringBuilder lOText = new StringBuilder(psCode.Length);
            int liAt = 0;

            while (liAt < psCode.Length)
            {
                char lcNow = psCode[liAt];
                char lcNext = liAt + 1 < psCode.Length ? psCode[liAt + 1] : '\0';

                if (lcNow == '/' && lcNext == '/')
                {
                    while (liAt < psCode.Length && psCode[liAt] != '\n')
                        liAt++;

                    continue;
                }

                if (lcNow == '/' && lcNext == '*')
                {
                    int liEnd = psCode.IndexOf("*/", liAt + 2, StringComparison.Ordinal);

                    liAt = liEnd < 0 ? psCode.Length : liEnd + 2;

                    continue;
                }

                bool lbVerbatim = (lcNow == '@' && lcNext == '"') || (lcNow == '$' && lcNext == '@' && liAt + 2 < psCode.Length && psCode[liAt + 2] == '"')
                    || (lcNow == '@' && lcNext == '$' && liAt + 2 < psCode.Length && psCode[liAt + 2] == '"');

                if (lbVerbatim)
                {
                    liAt = psCode.IndexOf('"', liAt) + 1;

                    while (liAt < psCode.Length)
                    {
                        if (psCode[liAt] == '"' && liAt + 1 < psCode.Length && psCode[liAt + 1] == '"')
                            liAt += 2;
                        else if (psCode[liAt] == '"')
                        {
                            liAt++;
                            break;
                        }
                        else
                            liAt++;
                    }

                    lOText.Append("\"\"");

                    continue;
                }

                if (lcNow == '"' || lcNow == '\'')
                {
                    char lcQuote = lcNow;

                    liAt++;

                    while (liAt < psCode.Length && psCode[liAt] != lcQuote && psCode[liAt] != '\n')
                        liAt += psCode[liAt] == '\\' ? 2 : 1;

                    liAt++;
                    lOText.Append(lcQuote).Append(lcQuote);

                    continue;
                }

                lOText.Append(lcNow);
                liAt++;
            }

            return lOText.ToString();
        }
    }
}
