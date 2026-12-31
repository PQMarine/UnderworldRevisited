using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// WHICH LANGUAGE THE PORT SHOWS: chosen at startup, before any window or panel is built, so a
    /// text taken when a window is built is the language's as well. The Game window's Language row
    /// switches it at once (Switch).
    ///
    /// The language is asked for, first that wins:
    ///   - the command line: -language de
    ///   - the environment variable UR_LANGUAGE=de
    ///   - in the editor, the pseudo-language switched on in the menu Underworld Revisited / Text
    ///     (UWLanguageMenu, kept in EditorPrefs)
    ///   - the Game window's Language row (UWUserSettings.Language); chosen there it takes effect at
    ///     once, also over the command line, which wins again at the next start.
    /// "en" or nothing is English. "pseudo" is the built-in test language (UWText.UsePseudo): every
    /// text of the port bracketed and about 40 % longer, to see a text that does not come through the
    /// table and where a longer language clips - no file needed.
    ///
    /// ONE CODE, TWO FILES in Languages beside the game (beside the executable; in the editor the
    /// project folder), either or both:
    ///   - Languages/&lt;code&gt;.tsv: the port's own texts (UWText, the format described there);
    ///   - Languages/&lt;code&gt;.strings.tsv: the game's own texts, laid over the player's English
    ///     STRINGS.PAK when the data is loaded (UWGameTextPack, UWLevelArt; GameTextFile) - for the
    ///     second game Languages/UW2/&lt;code&gt;.strings.tsv (UWGameTextPack.PathOf), so
    ///     each game takes its own; the port's own texts serve both.
    /// A missing file, or a missing line in one, keeps the English.
    /// </summary>
    public static class UWLanguage
    {
        public const string CommandLineSwitch = "-language";

        public const string EnvironmentVariable = "UR_LANGUAGE";

        /// <summary>The editor's choice (UWLanguageMenu).</summary>
        public const string EditorPrefsKey = "UnderworldRevisited.Language";

        /// <summary>The language files' folder beside the game.</summary>
        public const string FolderName = "Languages";

        /// <summary>English, the code that needs no file.</summary>
        public const string EnglishCode = "en";

        /// <summary>English in the Language row: in its own words, whatever the language in force, as every
        /// other language shows its setting.Language.name.</summary>
        public const string EnglishName = "English";

        /// <summary>The code in force since startup: empty for English, else the code (the pseudo-language
        /// included).</summary>
        public static string Current { get; private set; } = string.Empty;

        /// <summary>The game-text pack of the language in force for a game (
        /// Languages/&lt;code&gt;.strings.tsv, the second game's Languages/UW2/&lt;code&gt;.strings.tsv), or null
        /// when it has none - the data is then loaded with the English strings. Asked anew each time, so a
        /// switch of the game takes the other game's pack with its data.</summary>
        public static string GameTextFile(UWGame game)
        {
            if (Current.Length == 0 || Current == UWText.PseudoLanguage)
                return null;

            string path = GameTextFileOf(Current, game);

            return File.Exists(path) ? path : null;
        }

        /// <summary>The folder the game runs from: beside the executable in a build (dataPath is its
        /// _Data folder), the project folder in the editor.</summary>
        public static string GameFolder => Path.GetDirectoryName(Application.dataPath);

        /// <summary>The file a language code's own texts are read from.</summary>
        public static string FileOf(string code)
        {
            return Path.Combine(GameFolder, FolderName, code + ".tsv");
        }

        /// <summary>The file a language code's game texts of a game are read from.</summary>
        public static string GameTextFileOf(string code, UWGame game)
        {
            return UWGameTextPack.PathOf(Path.Combine(GameFolder, FolderName), game, code);
        }

        public static void ChooseAtStartup(UWUserSettings settings)
        {
            Apply(settings, Requested(settings));
        }

        /// <summary>The code asked for (see the class), or empty for English.</summary>
        public static string Requested(UWUserSettings settings)
        {
            string[] args = Environment.GetCommandLineArgs();

            for (int at = 0; at + 1 < args.Length; at++)
            {
                if (args[at] == CommandLineSwitch)
                    return args[at + 1];
            }

            string code = Environment.GetEnvironmentVariable(EnvironmentVariable);

            if (!string.IsNullOrEmpty(code))
                return code;

#if UNITY_EDITOR
            code = UnityEditor.EditorPrefs.GetString(EditorPrefsKey, string.Empty);

            if (!string.IsNullOrEmpty(code))
                return code;
#endif

            return settings.Language;
        }

        /// <summary>Whether a text is a language code: letters, digits, - and _ (a name, never a path).</summary>
        public static bool IsCode(string code)
        {
            if (string.IsNullOrEmpty(code))
                return false;

            foreach (char ch in code)
            {
                if (!char.IsLetterOrDigit(ch) && ch != '-' && ch != '_')
                    return false;
            }

            return true;
        }

        /// <summary>
        /// The languages found beside the game, sorted: every code with a Languages/&lt;code&gt;.tsv, a
        /// Languages/&lt;code&gt;.strings.tsv or a Languages/UW2/&lt;code&gt;.strings.tsv - the Game window's
        /// Language row lists them after English.
        /// English itself (an en.tsv written as a template) is not listed; an unreadable folder lists
        /// nothing.
        /// </summary>
        public static List<string> Available()
        {
            SortedSet<string> codes = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                string folder = Path.Combine(GameFolder, FolderName);
                string uw2 = Path.Combine(folder, UWGameTextPack.FolderOf(UWGame.Uw2));
                List<string> files = new List<string>();

                if (Directory.Exists(folder))
                    files.AddRange(Directory.GetFiles(folder, "*.tsv"));

                if (Directory.Exists(uw2))
                    files.AddRange(Directory.GetFiles(uw2, "*" + UWGameTextPack.FileSuffix));

                foreach (string file in files)
                {
                    string name = Path.GetFileName(file);
                    string code = name.EndsWith(UWGameTextPack.FileSuffix, StringComparison.OrdinalIgnoreCase)
                        ? name.Substring(0, name.Length - UWGameTextPack.FileSuffix.Length)
                        : name.Substring(0, name.Length - ".tsv".Length);

                    if (IsCode(code) && !string.Equals(code, EnglishCode, StringComparison.OrdinalIgnoreCase))
                        codes.Add(code);
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning("UWLanguage: the languages could not be listed: " + error.Message);
            }

            return new List<string>(codes);
        }

        /// <summary>The id of a language's own name in its file (Languages/&lt;code&gt;.tsv).</summary>
        public const string NameId = "setting.Language.name";

        /// <summary>
        /// A LANGUAGE'S OWN NAME for the Language row: its setting.Language.name ("Deutsch", "日本語"),
        /// read from the line in its Languages/&lt;code&gt;.tsv without loading the rest; the code where the
        /// file is missing, unreadable or names none. The modern font draws a name in another script with
        /// the system's fonts, as Unity's dynamic fonts fall back to them.
        /// </summary>
        public static string DisplayName(string code)
        {
            try
            {
                string path = FileOf(code);

                if (File.Exists(path))
                {
                    string prefix = NameId + "\t";

                    foreach (string line in File.ReadLines(path))
                    {
                        if (!line.StartsWith(prefix, StringComparison.Ordinal))
                            continue;

                        string name = line.Substring(prefix.Length).Trim();

                        return name.Length > 0 ? name : code;
                    }
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning("UWLanguage: the name of " + code + " could not be read: " + error.Message);
            }

            return code;
        }

        /// <summary>Puts a language in force; English for an empty, unknown or unreadable one. The
        /// port's own texts change at once; the game texts follow the next time the data is loaded
        /// (GameTextFile) - or at once through Switch, which calls this. The language's own fonts
        /// (grammar.rule.font, UWFallbackFont) follow its texts at once.</summary>
        public static void Apply(UWUserSettings settings, string code)
        {
            ApplyTexts(code);
            UWFallbackFont.Apply();
            UWTextLabel.FollowLanguage(settings, Current, UWLanguageFont.ModernClassicFontWanted, UWLanguageFont.ClassicBoldWanted);
            UWPictureFiles.Apply(Current);
        }

        private static void ApplyTexts(string code)
        {
            string trimmedCode = (code ?? string.Empty).Trim();

            Current = string.Empty;

            UWTextLine.UseEnglish();

            if (trimmedCode.Length == 0 || trimmedCode == EnglishCode)
            {
                UWText.UseEnglish();

                return;
            }

            if (trimmedCode == UWText.PseudoLanguage)
            {
                UWText.UsePseudo();
                Current = trimmedCode;
                Debug.Log("UWLanguage: the pseudo-language (" + UWText.TextIds.Count + " texts, lengthened and in brackets)");

                return;
            }

            if (!IsCode(trimmedCode))
            {
                Debug.LogWarning("UWLanguage: \"" + trimmedCode + "\" is no language code - English");
                UWText.UseEnglish();

                return;
            }

            string path = FileOf(trimmedCode);
            string gameText = GameTextFileOf(trimmedCode, UWGame.Uw1);
            string gameTextUw2 = GameTextFileOf(trimmedCode, UWGame.Uw2);
            bool hasGameText = File.Exists(gameText) || File.Exists(gameTextUw2);

            if (!File.Exists(path) && !hasGameText)
            {
                Debug.LogWarning("UWLanguage: neither " + path + " nor " + gameText + " nor " + gameTextUw2 + " - English");
                UWText.UseEnglish();

                return;
            }

            Current = trimmedCode;

            // The letters the text entries take beyond ASCII: the language's grammar's
            // (German: the umlauts and the sharp s; a language without a class of its own: its header's) and
            // the letter grid's alphabet with its letters (UWTextLine.UseLanguage).
            UWTextLine.UseLanguage(UWGrammar.For(trimmedCode));

            if (hasGameText)
                Debug.Log("UWLanguage: " + trimmedCode + ", the game's texts when the data is loaded: the first game's "
                    + (File.Exists(gameText) ? "from " + gameText : "English") + ", the second game's "
                    + (File.Exists(gameTextUw2) ? "from " + gameTextUw2 : "English"));

            if (!File.Exists(path))
            {
                // Only the game's texts: the port's own stay English (and with them the header's alphabet).
                UWText.UseEnglish();
                UWTextLine.UseLanguage(UWGrammar.For(trimmedCode));

                return;
            }

            UWTextLanguageFile file = UWText.LoadLanguage(trimmedCode, path);

            if (file == null)
            {
                Debug.LogWarning("UWLanguage: " + path + " could not be read - English");

                return;
            }

            // A language without a grammar class of its own names its letters in its file's header
            // (grammar.rule.letters, UWGrammarGeneric) and every language may name its
            // alphabet (grammar.rule.alphabet): taken again now it is in force.
            UWTextLine.UseLanguage(UWGrammar.For(trimmedCode));

            Debug.Log("UWLanguage: " + trimmedCode + " from " + path + ", " + file.Texts.Count + " of " + UWText.TextIds.Count
                + " texts, " + file.Problems.Count + " lines skipped");

            for (int at = 0; at < file.Problems.Count && at < 20; at++)
                Debug.LogWarning("UWLanguage: " + file.Problems[at]);
        }

        /// <summary>
        /// ANOTHER LANGUAGE AT ONCE: the Game window's Language row takes effect without a restart.
        /// Apply puts the port's own texts and the typed letters in
        /// force; the game's texts of the data loaded so far are laid anew over a fresh copy of the
        /// English strings (UWGameData.UseGameText: in place, the grammar chosen again), and the change is
        /// counted (UWText.LanguageVersion) so every window and HUD part that keeps a text takes it anew.
        /// Lines already in the message scroll stay as they were written; a conversation that is open
        /// keeps the lines it has taken (its next ones are the new language's).
        /// </summary>
        public static void Switch(UWSceneObjects scene, string code)
        {
            string before = Current;

            Apply(scene.Settings, code);

            DataImport data = scene.LevelArt.Data;
            string gameText = GameTextFile(scene.Installation.Game.Game);

            if (data != null && data.GameData.GameTextFile != gameText)
            {
                if (data.GameData.UseGameText(gameText, out UWGameTextPack pack))
                    LogGameText(pack, gameText);
                else
                    Debug.LogWarning("UWLanguage: STRINGS.PAK could not be read again - the game's texts stay as they were");
            }

            UWText.MarkGameTextChanged();

            Debug.Log("UWLanguage: switched from " + (before.Length == 0 ? EnglishCode : before) + " to "
                + (Current.Length == 0 ? EnglishCode : Current) + " while the game runs");
        }

        /// <summary>What the data loader reports after laying a game-text pack over the strings.</summary>
        public static void LogGameText(UWGameTextPack pack, string file)
        {
            if (string.IsNullOrEmpty(file))
                return;

            if (pack == null)
            {
                Debug.LogWarning("UWLanguage: " + file + " could not be read - the game's texts stay English");

                return;
            }

            // Mismatched: entries translating other English than this game's (their checksum) - a mod or another release
            // changed those lines, which keep their English.
            Debug.Log("UWLanguage: the game's texts, " + pack.Applied + " strings from " + file + ", " + pack.EmptyRows
                + " left English, " + pack.Mismatched + " kept English as the game's English differs (checksum), "
                + (pack.Problems.Count - pack.Mismatched) + " lines skipped");

            for (int at = 0; at < pack.Problems.Count && at < 20; at++)
                Debug.LogWarning("UWLanguage: " + pack.Problems[at]);
        }
    }
}
