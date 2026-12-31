using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE DETERMINISM LINT: the engine-free core (Assets/UWDataImport) must
    /// give the same result on every machine and in the coming C++ twin, so these constructs are counted per file and
    /// pinned in Pins/determinism.txt:
    ///
    ///   round          Math.Round / MathF.Round - banker's rounding by default; UWRounding names the rule instead (and is
    ///                  the one file left out of this count)
    ///   float math     Math(F).Sin, Cos, Tan, Atan, Atan2, Pow, Sqrt, Exp, Log - the original uses integer tables
    ///   dictionary     foreach over a Dictionary or HashSet (or its Keys, Values) declared in the same file - its order
    ///                  is the runtime's, not the data's
    ///   sort comparer  .Sort( with an argument - List.Sort is not stable, equal keys may come out in any order
    ///   system random  new Random( / new System.Random( - the runtime's algorithm; UWSessionRandom is the original's
    ///   next double    .NextDouble( - a float draw no original roll makes
    ///
    /// The pin file is the allow-list of the sites that exist and only stops new ones: a count that grows, or a file and kind
    /// that is new, fails. A count that falls fails too until it is recorded again (--only Determinism --record), so the
    /// list stays exact. Comments and strings are left out of the count. A heuristic, not a
    /// parser: a site it cannot see (a dictionary passed in from another file) stays the review's.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static readonly (string Kind, Regex Pattern)[] s_lintPatterns =
        {
            ("round", new Regex(@"\bMath[F]?\s*\.\s*Round\s*\(", RegexOptions.Compiled)),
            ("float math", new Regex(@"\bMath[F]?\s*\.\s*(Sin|Cos|Tan|Atan|Atan2|Pow|Sqrt|Exp|Log)\s*\(", RegexOptions.Compiled)),
            ("sort comparer", new Regex(@"\.\s*Sort\s*\(\s*[^)\s]", RegexOptions.Compiled)),
            ("system random", new Regex(@"\bnew\s+(System\s*\.\s*)?Random\s*\(", RegexOptions.Compiled)),
            ("next double", new Regex(@"\.\s*NextDouble\s*\(", RegexOptions.Compiled)),
        };

        /// <summary>A field, a local or a parameter declared as a Dictionary or a HashSet: its name.</summary>
        private static readonly Regex s_lintUnorderedDeclaration = new Regex(
            @"\b(?:Sorted)?(?:Dictionary|HashSet|ConcurrentDictionary)\s*<(?:[^<>]|<[^<>]*>)*>\??\s+(\w+)\s*[;=,)]", RegexOptions.Compiled);

        private static readonly Regex s_lintForeach = new Regex(@"\bforeach\s*\([^)]*?\bin\s+(?:this\.)?(\w+)(?:\s*\.\s*(?:Keys|Values))?\s*\)",
            RegexOptions.Compiled);

        private static void CheckDeterminism(CheckContext context)
        {
            Check.Group("Determinism lint (the core's rounding, float math, unordered loops, sorts and generators, pinned)");

            string root = CheckContext.ProjectRoot;

            if (root == null)
            {
                Check.Pass("determinism", "no source tree here, nothing to check");

                return;
            }

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            int files = 0;

            // THE RULES ONLY: the files of Core/Rules/UWRules.csproj, the set a C++ twin
            // mirrors; sound, art, installation and the UI models are not counted.
            foreach (string relative in RulesFiles(out _))
            {
                string path = Path.Combine(root, relative);
                string code = LintStripCommentsAndStrings(File.ReadAllText(path));
                Dictionary<string, int> counts = LintCount(code);

                files++;

                // UWRounding is where the rounding rules are named, the one place Math.Round belongs.
                if (Path.GetFileName(path) == "UWRounding.cs")
                    counts.Remove("round");

                foreach (KeyValuePair<string, int> count in counts)
                    if (count.Value > 0)
                        now[relative + " | " + count.Key] = count.Value.ToString();
            }

            Check.Pass("determinism: core files read", files.ToString());

            // The family of a line is its kind, so the pass lines read "round: 12 as pinned".
            ComparePins(context, "determinism.txt", "determinism", now,
                key => key.Substring(key.IndexOf(" | ", StringComparison.Ordinal) + 3));
        }

        /// <summary>The kinds counted in one file (comments and strings already gone).</summary>
        private static Dictionary<string, int> LintCount(string code)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);

            foreach ((string kind, Regex pattern) in s_lintPatterns)
                counts[kind] = pattern.Matches(code).Count;

            HashSet<string> unordered = new HashSet<string>(StringComparer.Ordinal);

            foreach (Match match in s_lintUnorderedDeclaration.Matches(code))
                if (!match.Value.StartsWith("Sorted", StringComparison.Ordinal))
                    unordered.Add(match.Groups[1].Value);

            int loops = 0;

            foreach (Match match in s_lintForeach.Matches(code))
                if (unordered.Contains(match.Groups[1].Value))
                    loops++;

            counts["dictionary"] = loops;

            return counts;
        }

        /// <summary>The code without // and /* */ comments and without the contents of string and char literals (verbatim
        /// and interpolated strings included, roughly), so a word in a comment or a message is not counted.</summary>
        private static string LintStripCommentsAndStrings(string code)
        {
            StringBuilder text = new StringBuilder(code.Length);
            int at = 0;

            while (at < code.Length)
            {
                char now = code[at];
                char next = at + 1 < code.Length ? code[at + 1] : '\0';

                if (now == '/' && next == '/')
                {
                    while (at < code.Length && code[at] != '\n')
                        at++;

                    continue;
                }

                if (now == '/' && next == '*')
                {
                    int end = code.IndexOf("*/", at + 2, StringComparison.Ordinal);

                    at = end < 0 ? code.Length : end + 2;

                    continue;
                }

                bool verbatim = (now == '@' && next == '"') || (now == '$' && next == '@' && at + 2 < code.Length && code[at + 2] == '"')
                    || (now == '@' && next == '$' && at + 2 < code.Length && code[at + 2] == '"');

                if (verbatim)
                {
                    at = code.IndexOf('"', at) + 1;

                    while (at < code.Length)
                    {
                        if (code[at] == '"' && at + 1 < code.Length && code[at + 1] == '"')
                            at += 2;
                        else if (code[at] == '"')
                        {
                            at++;
                            break;
                        }
                        else
                            at++;
                    }

                    text.Append("\"\"");

                    continue;
                }

                if (now == '"' || now == '\'')
                {
                    char quote = now;

                    at++;

                    while (at < code.Length && code[at] != quote && code[at] != '\n')
                        at += code[at] == '\\' ? 2 : 1;

                    at++;
                    text.Append(quote).Append(quote);

                    continue;
                }

                text.Append(now);
                at++;
            }

            return text.ToString();
        }
    }
}
