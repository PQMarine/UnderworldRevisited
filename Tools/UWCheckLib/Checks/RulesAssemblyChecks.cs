using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE RULES AS AN ASSEMBLY OF THEIR OWN (cleanup plan 2, phase C step 7, 2026-12-01): Core/Rules/UWRules.csproj compiles
    /// the rules a C++ twin mirrors - every core file of the namespace UWDataImport.UWData and the facade DataImport.cs,
    /// without the UI models listed in Core/UWUiModels.txt - and builds with this self-check (UWSelfCheck references it
    /// without its output), so a rule that reaches for the sound, the art, the installation or a UI model breaks the
    /// build. Unity keeps one assembly and every file where it is (no folder move, decision D5 later).
    ///
    /// This group keeps the project to the rule: its Compile items must be exactly that set (a new rule file is added, a
    /// UI model left out), and every name of the list must be a file. --record writes the items anew.
    /// </summary>
    public static partial class SelfChecks
    {
        private const string RulesProject = "Core/Rules/UWRules.csproj";

        private const string UiModelsList = "Core/UWUiModels.txt";

        private static readonly Regex msRulesNamespace = new Regex(@"^\s*namespace\s+UWDataImport\.UWData\b", RegexOptions.Multiline | RegexOptions.Compiled);

        /// <summary>The rules' files, relative to the project root with forward slashes, sorted; null without a source tree.</summary>
        internal static List<string> RulesFiles(out List<string> psMissingModels)
        {
            psMissingModels = new List<string>();

            string lsRoot = CheckContext.ProjectRoot;

            if (lsRoot == null)
                return null;

            HashSet<string> lOModels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string lsLine in File.ReadAllLines(Path.Combine(lsRoot, UiModelsList)))
            {
                string lsName = lsLine.Trim();

                if (lsName.Length > 0 && !lsName.StartsWith("#", StringComparison.Ordinal))
                    lOModels.Add(lsName);
            }

            HashSet<string> lOSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> lsFiles = new List<string>();
            string lsCore = Path.Combine(lsRoot, "Assets", "UWDataImport");

            foreach (string lsPath in Directory.GetFiles(lsCore, "*.cs", SearchOption.AllDirectories))
            {
                string lsName = Path.GetFileName(lsPath);

                lOSeen.Add(lsName);

                bool lbRules = lsName == "DataImport.cs" || msRulesNamespace.IsMatch(File.ReadAllText(lsPath));

                if (lbRules && !lOModels.Contains(lsName))
                    lsFiles.Add(Path.GetRelativePath(lsRoot, lsPath).Replace('\\', '/'));
            }

            foreach (string lsModel in lOModels)
                if (!lOSeen.Contains(lsModel))
                    psMissingModels.Add(lsModel);

            lsFiles.Sort(StringComparer.Ordinal);

            return lsFiles;
        }

        private static void fCheckRulesAssembly(CheckContext pOContext)
        {
            Check.Group("Rules assembly (Core/UWRules.csproj: the rules without the UI models, sound, art and installation)");

            List<string> lsFiles = RulesFiles(out List<string> lsMissing);

            if (lsFiles == null)
            {
                Check.Pass("rules assembly", "no source tree here, nothing to check");

                return;
            }

            Check.Bool("rules assembly: every UI model of the list is a file" + (lsMissing.Count > 0 ? " (missing: "
                + string.Join(", ", lsMissing) + ")" : ""), lsMissing.Count == 0, true);

            string lsProject = Path.Combine(CheckContext.ProjectRoot, RulesProject);
            string lsText = File.ReadAllText(lsProject);
            List<string> lsInProject = Regex.Matches(lsText, @"<Compile Include=""\.\.\\\.\.\\([^""]+)"" />")
                .Cast<Match>().Select(m => m.Groups[1].Value.Replace('\\', '/')).ToList();

            if (pOContext.Record)
            {
                string lsNl = lsText.Contains("\r\n") ? "\r\n" : "\n";
                StringBuilder lOItems = new StringBuilder();

                foreach (string lsFile in lsFiles)
                    lOItems.Append(@"    <Compile Include=""..\..\").Append(lsFile.Replace('/', '\\')).Append("\" />").Append(lsNl);

                const string Begin = "<!-- RULES FILES (written by the self-check group RulesAssembly when it records) -->";
                const string End = "<!-- END OF RULES FILES -->";
                int liBegin = lsText.IndexOf(Begin, StringComparison.Ordinal);
                int liEnd = lsText.IndexOf(End, StringComparison.Ordinal);

                if (liBegin < 0 || liEnd < liBegin)
                {
                    Check.Fail("rules assembly: record", "the markers are missing in " + RulesProject);

                    return;
                }

                string lsNew = lsText.Substring(0, liBegin + Begin.Length) + lsNl + lOItems + "    " + lsText.Substring(liEnd);

                File.WriteAllText(lsProject, lsNew);
                Check.Pass("rules assembly: recorded", lsFiles.Count + " files");

                return;
            }

            List<string> lsAdded = lsFiles.Except(lsInProject, StringComparer.Ordinal).ToList();
            List<string> lsGone = lsInProject.Except(lsFiles, StringComparer.Ordinal).ToList();

            if (lsAdded.Count == 0 && lsGone.Count == 0)
                Check.Pass("rules assembly: the project holds exactly the rules", lsFiles.Count + " files");
            else
                Check.Fail("rules assembly: the project holds exactly the rules", "not in it: " + string.Join(", ", lsAdded.Take(8))
                    + "; not rules: " + string.Join(", ", lsGone.Take(8)) + " - re-record with --only RulesAssembly --record if meant");
        }
    }
}
