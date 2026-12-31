using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE MODERN INTERFACE NAMES NO GAME (one interface, one session): the modern windows ask the running game through
    /// IUWModernSession and its domain interfaces, so no UWModern* source may name a component of either game.
    /// A scan of the sources, comments left out. Excepted are the two games' own sides
    /// (IUWModernGame, IUWModernArt) and the root's wiring (UWModernUi).
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>What a window may not name: the first game's components and the second game's.</summary>
        private static readonly string[] s_seamForbidden =
        {
            "UWCharacter", "UWInventory", "UWGameUI", "UWHudRunes", "UWPlayerRecordUw1", "UWItemDrag",
            "UWGameScreenUw2", "UWWorldViewUw2", "UWVitalsUw2", "UWPlayerRecordUw2", "UWWaitingClickUw2"
        };

        /// <summary>The games' own sides among the UWModern* sources.</summary>
        private static readonly HashSet<string> s_seamGameSide = new HashSet<string>(StringComparer.Ordinal)
        {
            "UWModernUi.cs", "UWModernGameUw1.cs", "UWModernGameUw2.cs", "UWModernArtUw1.cs", "UWModernArtUw2.cs"
        };

        private static void CheckModernInterfaceSeam()
        {
            Check.Group("Modern interface: the windows name no game (rule 1 of the UW2 plan's modern interface)");

            string root = CheckContext.ProjectRoot;

            if (root == null)
            {
                Check.Pass("windows: no game's component named", "skipped - no source tree");

                return;
            }

            string folder = Path.Combine(root, "Assets", "UWScripts");
            Regex token = new Regex("\\b(" + string.Join("|", s_seamForbidden) + ")\\b");
            StringBuilder found = new StringBuilder();
            int files = 0;

            foreach (string file in Directory.GetFiles(folder, "UWModern*.cs", SearchOption.AllDirectories))
            {
                string name = Path.GetFileName(file);

                if (s_seamGameSide.Contains(name))
                    continue;

                files++;

                string[] lines = File.ReadAllLines(file);

                for (int line = 0; line < lines.Length; line++)
                {
                    // Comments may name what a window replaced or stands beside.
                    string code = Regex.Replace(lines[line], "//.*$", string.Empty);

                    foreach (Match match in token.Matches(code))
                        found.Append(name).Append(':').Append(line + 1).Append(' ').Append(match.Value).Append("; ");
                }
            }

            Check.Bool("windows: sources found", files > 30, true);
            Check.Str("windows: no game's component named", found.ToString(), string.Empty);
        }
    }
}
