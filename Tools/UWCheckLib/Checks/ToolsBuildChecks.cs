using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// EVERY TOOL BUILDS WITH THE SELF-CHECK (2026-12-03): Tools/UWSelfCheck/UWSelfCheck.csproj references every other
    /// project under Tools and Core - the tools without their output - so a change of the core that a tool does not follow
    /// breaks the self-check's build at once. Until then nothing built uwdump but the release packaging: release 0.30.2
    /// found it broken for a day (UWLevel.MapNotes had moved to the world with the first game's LEV.ARK through the
    /// archive), and uwdump is the translation kit's tool.
    ///
    /// This group keeps the list whole: every project file under Tools and Core is the self-check's own or is reached
    /// from it through ProjectReference items, so a new tool cannot be left out.
    /// </summary>
    public static partial class SelfChecks
    {
        private const string SelfCheckProject = "Tools/UWSelfCheck/UWSelfCheck.csproj";

        private static readonly Regex msProjectReference = new Regex(@"<ProjectReference\s+Include=""([^""]+)""", RegexOptions.Compiled);

        /// <summary>The project files a project builds with itself: its ProjectReference items and theirs, as full
        /// paths, the project first.</summary>
        internal static List<string> ProjectsBuiltWith(string psProject)
        {
            List<string> lsBuilt = new List<string>();
            Queue<string> lOOpen = new Queue<string>();

            lOOpen.Enqueue(Path.GetFullPath(psProject));

            while (lOOpen.Count > 0)
            {
                string lsNext = lOOpen.Dequeue();

                if (lsBuilt.Contains(lsNext, StringComparer.OrdinalIgnoreCase) || !File.Exists(lsNext))
                    continue;

                lsBuilt.Add(lsNext);

                foreach (Match lOMatch in msProjectReference.Matches(File.ReadAllText(lsNext)))
                    lOOpen.Enqueue(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(lsNext), lOMatch.Groups[1].Value.Replace('\\', Path.DirectorySeparatorChar))));
            }

            return lsBuilt;
        }

        private static void fCheckToolsBuild()
        {
            Check.Group("Tools build (every project under Tools and Core builds with the self-check)");

            string lsRoot = CheckContext.ProjectRoot;

            if (lsRoot == null)
            {
                Check.Pass("tools build", "no source tree here, nothing to check");

                return;
            }

            List<string> lsBuilt = ProjectsBuiltWith(Path.Combine(lsRoot, SelfCheckProject));
            List<string> lsAll = new List<string>();

            foreach (string lsFolder in new[] { "Tools", "Core" })
            {
                string lsPath = Path.Combine(lsRoot, lsFolder);

                if (!Directory.Exists(lsPath))
                    continue;

                foreach (string lsProject in Directory.GetFiles(lsPath, "*.csproj", SearchOption.AllDirectories))
                {
                    string lsRelative = Path.GetRelativePath(lsRoot, lsProject).Replace('\\', '/');

                    // Not what a build leaves behind.
                    if (!lsRelative.Contains("/obj/") && !lsRelative.Contains("/bin/"))
                        lsAll.Add(Path.GetFullPath(lsProject));
                }
            }

            lsAll.Sort(StringComparer.OrdinalIgnoreCase);

            List<string> lsLeftOut = lsAll.Where(psProject => !lsBuilt.Contains(psProject, StringComparer.OrdinalIgnoreCase))
                .Select(psProject => Path.GetRelativePath(lsRoot, psProject).Replace('\\', '/')).ToList();

            Check.Bool("tools build: the self-check's project is found with its references", lsBuilt.Count > 1, true);

            if (lsLeftOut.Count == 0)
                Check.Pass("tools build: every project builds with the self-check", lsAll.Count + " projects");
            else
                Check.Fail("tools build: every project builds with the self-check", "not built with it: " + string.Join(", ", lsLeftOut)
                    + " - add a ProjectReference with ReferenceOutputAssembly=\"false\" to " + SelfCheckProject);
        }
    }
}
