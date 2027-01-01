using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE CORE'S SHARED FILES AND THE TYPES OF ONE GAME (Docs/ARCHITECTURE.md): what belongs to one game stands in a file whose
    /// name ends in Uw1 or Uw2, and a shared file reaches it through the game's profile, not by its name. This check reads the
    /// core's C# files without comments and strings and lists every shared file that names a type of one game. Those there are
    /// pinned (Pins/game-links.txt), so a new one shows: ask the profile instead, or record it when it is meant.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static readonly Regex s_gameTypeName = new Regex(@"\bI?UW\w+Uw[12]\b", RegexOptions.Compiled);

        /// <summary>A file of one game, a partial one's second part too (UWTrapRulesUw2.Hacks.cs).</summary>
        private static readonly Regex s_gameFileName = new Regex(@"Uw[12](\.\w+)?\.cs$", RegexOptions.Compiled);

        /// <summary>Where the games' parts are put together: the place that has to know both.</summary>
        private const string GameSessionServicesFile = "UWGameSession.Services.cs";

        private static void CheckGameLinks(CheckContext context)
        {
            Check.Group("Game links (the core's shared files and the types of one game)");

            string root = CheckContext.ProjectRoot;
            string core = root != null ? Path.Combine(root, "Assets", "UWDataImport") : null;

            if (core == null || !Directory.Exists(core))
            {
                Check.Pass("game links", "no source tree here, nothing to check");

                return;
            }

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            int shared = 0;

            foreach (string path in Directory.GetFiles(core, "*.cs", SearchOption.AllDirectories))
            {
                string name = Path.GetFileName(path);

                if (name == GameSessionServicesFile || s_gameFileName.IsMatch(name))
                    continue;

                shared++;

                SortedSet<string> types = new SortedSet<string>(StringComparer.Ordinal);

                foreach (Match match in s_gameTypeName.Matches(LintStripCommentsAndStrings(File.ReadAllText(path))))
                    types.Add(match.Value);

                if (types.Count > 0)
                    now[Path.GetRelativePath(core, path).Replace('\\', '/')] = string.Join(", ", types);
            }

            Check.Bool("game links: the shared files are seen", shared > 100, true);
            ComparePins(context, "game-links.txt", "game links", now, key => key.Substring(0, key.LastIndexOf('/')));
        }
    }
}
