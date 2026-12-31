using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The compiler proves the core's null handling (Core/Directory.Build.props makes its null warnings errors), but
    /// only in a file that opens with "#nullable enable" - Unity compiles the core as well and has no switch for a whole
    /// assembly definition. So this check reads every core file and fails on one without the line, on one that switches
    /// it off again, and on the operator that silences the compiler ("null!", "x!.y").
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static readonly Regex s_nullableOff = new Regex(@"^\s*#nullable\s+(disable|restore)", RegexOptions.Compiled | RegexOptions.Multiline);

        private static readonly Regex s_nullForgiven = new Regex(@"[\w)\]>]!\s*[.;,)\[\]}?]", RegexOptions.Compiled);

        private static void CheckNullTests()
        {
            Check.Group("Null tests (the core, read as text)");

            string root = CheckContext.ProjectRoot;

            if (root == null)
            {
                Check.Pass("null tests: every core file", "skipped - no source tree");

                return;
            }

            StringBuilder found = new StringBuilder();
            int files = 0;

            foreach (string file in Directory.GetFiles(Path.Combine(root, "Assets", "UWDataImport"), "*.cs", SearchOption.AllDirectories))
            {
                string text = File.ReadAllText(file);
                string code = s_commentsAndStrings.Replace(text, " ");

                files++;

                if (!text.StartsWith("#nullable enable", StringComparison.Ordinal))
                    found.Append(Path.GetFileName(file)).Append(": does not open with #nullable enable; ");

                if (s_nullableOff.IsMatch(code))
                    found.Append(Path.GetFileName(file)).Append(": switches the null warnings off; ");

                Match forgiven = s_nullForgiven.Match(code);

                if (forgiven.Success)
                    found.Append(Path.GetFileName(file)).Append(": silences the compiler with ").Append(forgiven.Value).Append("; ");
            }

            Check.Str("null tests: the compiler checks every core file, " + files + " files", files > 0 ? found.ToString() : "no files", "");
        }
    }
}
