using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Comments say what the code does and why, as it is today. History (dates, who decided, plan step ids) belongs
    /// in git, the changelog and DEVIATIONS.md. This check reads every C# file of the game and the tools and fails on
    /// a comment with a date of the project's time, "per user" or a plan reference (an older date, such as a
    /// licence's, is fine).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static readonly Regex s_commentOrString = new Regex(
            @"//[^\n]*|/\*.*?\*/|@""(?:[^""]|"""")*""|\$?""(?:[^""\\\n]|\\.)*""|'(?:[^'\\\n]|\\.)'",
            RegexOptions.Compiled | RegexOptions.Singleline);

        private static readonly Regex s_history = new Regex(
            @"\b20[2-9]\d-\d\d-\d\d\b|\bper (the )?user\b|\bcleanup (plan|step|phase)\b|\bTodo\.md\b|\bTodo \d|\bCLEANUP-PLAN",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static void CheckComments()
        {
            Check.Group("Comments (what and why, no history)");

            string root = CheckContext.ProjectRoot;

            if (root == null)
            {
                Check.Pass("comments: no history", "skipped - no source tree");

                return;
            }

            StringBuilder found = new StringBuilder();
            int files = 0;
            int hits = 0;

            foreach (string folder in new[] { "Assets", "Tools" })
            {
                foreach (string file in Directory.GetFiles(Path.Combine(root, folder), "*.cs", SearchOption.AllDirectories))
                {
                    string relative = file.Substring(root.Length).TrimStart('\\', '/').Replace('\\', '/');

                    if (relative.StartsWith("Assets/Standard Assets/", StringComparison.Ordinal)
                        || relative.StartsWith("Assets/Plugins/", StringComparison.Ordinal)
                        || relative.Contains("/bin/") || relative.Contains("/obj/")
                        || relative.EndsWith("/CommentChecks.cs", StringComparison.Ordinal))
                        continue;

                    files++;
                    string text = File.ReadAllText(file);

                    foreach (Match match in s_commentOrString.Matches(text))
                    {
                        if (!match.Value.StartsWith("/", StringComparison.Ordinal))
                            continue;

                        Match history = s_history.Match(match.Value);

                        if (!history.Success)
                            continue;

                        hits++;

                        if (hits <= 20)
                        {
                            int line = 1;

                            for (int i = 0; i < match.Index; i++)
                            {
                                if (text[i] == '\n')
                                    line++;
                            }

                            found.Append(relative).Append(':').Append(line).Append(" \"").Append(history.Value).Append("\"; ");
                        }
                    }
                }
            }

            Check.Str("comments: history in " + files + " files", hits == 0 ? "" : hits + ": " + found, "");
        }
    }
}
