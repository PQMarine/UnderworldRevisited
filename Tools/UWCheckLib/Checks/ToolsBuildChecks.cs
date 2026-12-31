using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// EVERY TOOL BUILDS WITH THE SELF-CHECK: Tools/UWSelfCheck/UWSelfCheck.csproj references every other project under
    /// Tools and Core - the tools without their output - so a change of the core that a tool does not follow breaks the
    /// self-check's build at once. uwdump is the translation kit's tool and must keep building.
    ///
    /// This group keeps the list whole: every project file under Tools and Core is the self-check's own or is reached
    /// from it through ProjectReference items, so a new tool cannot be left out.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const string SelfCheckProject = "Tools/UWSelfCheck/UWSelfCheck.csproj";

        private static readonly Regex s_projectReference = new Regex(@"<ProjectReference\s+Include=""([^""]+)""", RegexOptions.Compiled);

        /// <summary>The project files a project builds with itself: its ProjectReference items and theirs, as full
        /// paths, the project first.</summary>
        internal static List<string> ProjectsBuiltWith(string project)
        {
            List<string> built = new List<string>();
            Queue<string> open = new Queue<string>();

            open.Enqueue(Path.GetFullPath(project));

            while (open.Count > 0)
            {
                string next = open.Dequeue();

                if (built.Contains(next, StringComparer.OrdinalIgnoreCase) || !File.Exists(next))
                    continue;

                built.Add(next);

                foreach (Match match in s_projectReference.Matches(File.ReadAllText(next)))
                    open.Enqueue(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(next), match.Groups[1].Value.Replace('\\', Path.DirectorySeparatorChar))));
            }

            return built;
        }

        private static void CheckToolsBuild()
        {
            Check.Group("Tools build (every project under Tools and Core builds with the self-check)");

            string root = CheckContext.ProjectRoot;

            if (root == null)
            {
                Check.Pass("tools build", "no source tree here, nothing to check");

                return;
            }

            List<string> built = ProjectsBuiltWith(Path.Combine(root, SelfCheckProject));
            List<string> all = new List<string>();

            foreach (string folder in new[] { "Tools", "Core" })
            {
                string path = Path.Combine(root, folder);

                if (!Directory.Exists(path))
                    continue;

                foreach (string project in Directory.GetFiles(path, "*.csproj", SearchOption.AllDirectories))
                {
                    string relative = Path.GetRelativePath(root, project).Replace('\\', '/');

                    // Not what a build leaves behind.
                    if (!relative.Contains("/obj/") && !relative.Contains("/bin/"))
                        all.Add(Path.GetFullPath(project));
                }
            }

            all.Sort(StringComparer.OrdinalIgnoreCase);

            List<string> leftOut = all.Where(project => !built.Contains(project, StringComparer.OrdinalIgnoreCase))
                .Select(project => Path.GetRelativePath(root, project).Replace('\\', '/')).ToList();

            Check.Bool("tools build: the self-check's project is found with its references", built.Count > 1, true);

            if (leftOut.Count == 0)
                Check.Pass("tools build: every project builds with the self-check", all.Count + " projects");
            else
                Check.Fail("tools build: every project builds with the self-check", "not built with it: " + string.Join(", ", leftOut)
                    + " - add a ProjectReference with ReferenceOutputAssembly=\"false\" to " + SelfCheckProject);
        }
    }
}
