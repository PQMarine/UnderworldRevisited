using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The core's rules ask a game's facts (IUWGameProfile.Facts) or its variants, never the game's id. The id is still the
    /// key where it names a file format or a picture layout: the readers of the games' files and the UI models listed
    /// below. This check reads the core's C# files without comments and strings and fails on a comparison with
    /// UWGame.Uw1 or UWGame.Uw2 in any other file. The Unity side's choices by game belong to the front end and are not
    /// asked here.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static readonly Regex s_gameIdTest = new Regex(@"[!=]=\s*UWGame\.Uw[12]\b|\bUWGame\.Uw[12]\s*[!=]=",
            RegexOptions.Compiled);

        /// <summary>The files whose game id names a format or a layout, by their name.</summary>
        private static readonly HashSet<string> s_gameIdFormats = new HashSet<string>(StringComparer.Ordinal)
        {
            // The profile lookup itself.
            "UWGameProfileUw1.cs",
            // The games' files: textures, sounds, the player record, the levels' extras, the conversations, the cutscenes.
            "UWAutomapCode.cs", "UWConversations.cs", "UWCutsceneScript.cs", "UWGameData.cs", "UWMiscDataFiles.cs",
            "UWPlayerFile.cs",
            "UWSound.cs", "UWSoundsDat.cs", "UWTerrain.cs", "UWTextures.cs", "UWTransparencyTables.cs",
            "UWWeaponAnimations.cs", "UWRulesJson.cs", "UWGameTextPack.cs",
            // Pictures and layouts of the classic screens.
            "IUWClassicLayout.cs", "UWAutomapPainter.cs", "UWBackdropArt.cs", "UWCharacterSheet.cs", "UWLayoutPresets.cs",
            "UWMessageLogModel.cs", "UWPaletteRotation.cs", "UWPictureExtensions.cs", "UWPictureWords.cs",
            // The tick's stage sets of each game's front end.
            "UWGameTickStages.cs"
        };

        private static void CheckGameIds()
        {
            Check.Group("Game ids (the rules ask the facts and the variants)");

            string root = CheckContext.ProjectRoot;

            if (root == null)
            {
                Check.Pass("game ids: none in the rules", "skipped - no source tree");

                return;
            }

            StringBuilder found = new StringBuilder();
            int files = 0;
            int hits = 0;

            foreach (string file in Directory.GetFiles(Path.Combine(root, "Assets", "UWDataImport"), "*.cs", SearchOption.AllDirectories))
            {
                if (s_gameIdFormats.Contains(Path.GetFileName(file)))
                    continue;

                files++;
                string code = s_commentOrString.Replace(File.ReadAllText(file), match => new string(' ', match.Length));

                foreach (Match match in s_gameIdTest.Matches(code))
                {
                    hits++;

                    if (hits <= 20)
                    {
                        int line = 1;

                        for (int i = 0; i < match.Index; i++)
                        {
                            if (code[i] == '\n')
                                line++;
                        }

                        found.Append(Path.GetFileName(file)).Append(':').Append(line).Append("; ");
                    }
                }
            }

            Check.Str("game ids: tests outside the format readers in " + files + " files", hits == 0 ? "" : hits + ": " + found, "");
        }
    }
}
