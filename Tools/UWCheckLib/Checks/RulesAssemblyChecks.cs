using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE RULES AS AN ASSEMBLY OF THEIR OWN: Core/Rules/UWRules.csproj compiles
    /// the rules a C++ twin mirrors - every core file of the namespace UWDataImport.UWData and the facade DataImport.cs,
    /// without the UI models listed in Core/UWUiModels.txt - and builds with this self-check (UWSelfCheck references it
    /// without its output), so a rule that reaches for the sound, the art, the installation or a UI model breaks the
    /// build. Unity keeps one assembly and every file where it is.
    ///
    /// This group keeps the project to the rule: its Compile items must be exactly that set (a new rule file is added, a
    /// UI model left out), and every name of the list must be a file. --record writes the items anew.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const string RulesProject = "Core/Rules/UWRules.csproj";

        private const string UiModelsList = "Core/UWUiModels.txt";

        private static readonly Regex s_rulesNamespace = new Regex(@"^\s*namespace\s+UWDataImport\.UWData\b", RegexOptions.Multiline | RegexOptions.Compiled);

        /// <summary>The rules' files, relative to the project root with forward slashes, sorted; null without a source tree.</summary>
        internal static List<string> RulesFiles(out List<string> missingModels)
        {
            missingModels = new List<string>();

            string root = CheckContext.ProjectRoot;

            if (root == null)
                return null;

            HashSet<string> models = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string line in File.ReadAllLines(Path.Combine(root, UiModelsList)))
            {
                string name = line.Trim();

                if (name.Length > 0 && !name.StartsWith("#", StringComparison.Ordinal))
                    models.Add(name);
            }

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> files = new List<string>();
            string core = Path.Combine(root, "Assets", "UWDataImport");

            foreach (string path in Directory.GetFiles(core, "*.cs", SearchOption.AllDirectories))
            {
                string name = Path.GetFileName(path);

                seen.Add(name);

                bool rules = name == "DataImport.cs" || s_rulesNamespace.IsMatch(File.ReadAllText(path));

                if (rules && !models.Contains(name))
                    files.Add(Path.GetRelativePath(root, path).Replace('\\', '/'));
            }

            foreach (string model in models)
                if (!seen.Contains(model))
                    missingModels.Add(model);

            files.Sort(StringComparer.Ordinal);

            return files;
        }

        private static void CheckRulesAssembly(CheckContext context)
        {
            Check.Group("Rules assembly (Core/UWRules.csproj: the rules without the UI models, sound, art and installation)");

            List<string> files = RulesFiles(out List<string> missing);

            if (files == null)
            {
                Check.Pass("rules assembly", "no source tree here, nothing to check");

                return;
            }

            Check.Bool("rules assembly: every UI model of the list is a file" + (missing.Count > 0 ? " (missing: "
                + string.Join(", ", missing) + ")" : ""), missing.Count == 0, true);

            string project = Path.Combine(CheckContext.ProjectRoot, RulesProject);
            string text = File.ReadAllText(project);
            List<string> inProject = Regex.Matches(text, @"<Compile Include=""\.\.\\\.\.\\([^""]+)"" />")
                .Cast<Match>().Select(m => m.Groups[1].Value.Replace('\\', '/')).ToList();

            if (context.Record)
            {
                string nl = text.Contains("\r\n") ? "\r\n" : "\n";
                StringBuilder items = new StringBuilder();

                foreach (string file in files)
                    items.Append(@"    <Compile Include=""..\..\").Append(file.Replace('/', '\\')).Append("\" />").Append(nl);

                const string Begin = "<!-- RULES FILES (written by the self-check group RulesAssembly when it records) -->";
                const string End = "<!-- END OF RULES FILES -->";
                int begin = text.IndexOf(Begin, StringComparison.Ordinal);
                int end = text.IndexOf(End, StringComparison.Ordinal);

                if (begin < 0 || end < begin)
                {
                    Check.Fail("rules assembly: record", "the markers are missing in " + RulesProject);

                    return;
                }

                string newText = text.Substring(0, begin + Begin.Length) + nl + items + "    " + text.Substring(end);

                File.WriteAllText(project, newText);
                Check.Pass("rules assembly: recorded", files.Count + " files");

                return;
            }

            List<string> added = files.Except(inProject, StringComparer.Ordinal).ToList();
            List<string> gone = inProject.Except(files, StringComparer.Ordinal).ToList();

            if (added.Count == 0 && gone.Count == 0)
                Check.Pass("rules assembly: the project holds exactly the rules", files.Count + " files");
            else
                Check.Fail("rules assembly: the project holds exactly the rules", "not in it: " + string.Join(", ", added.Take(8))
                    + "; not rules: " + string.Join(", ", gone.Take(8)) + " - re-record with --only RulesAssembly --record if meant");
        }
    }
}
