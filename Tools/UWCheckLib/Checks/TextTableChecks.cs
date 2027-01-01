using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The port's own texts (UWText.T and F, the English table UWTextEnglish, the language files). The table: every id
    /// once, well formed, not empty; every setting row's id there. The code (Assets, read as text): every id it names
    /// exists, every F call passes as many arguments as its English text has placeholders, no T call names a text with
    /// placeholders, and every id of the table is named somewhere. The languages: the pseudo-language changes every text,
    /// keeps its placeholders and tags and makes it at least 2.8 times as long; a language file in the pseudo-language for
    /// half the ids, with bad lines, loads, reports exactly the bad lines and falls back to English per id. Data-free.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static readonly Regex s_textId = new Regex(@"^[a-z]+(\.[A-Za-z0-9_\-]+)+$");

        /// <summary>The areas of the table (UWTextEnglish); a literal in the code that starts with
        /// one of these and a dot is taken for an id.</summary>
        private static readonly string[] s_textAreas =
            { "setting", "setup", "keys", "pad", "help", "editor", "layout", "menu", "hud", "prompt", "effects", "grid", "grammar", "msg", "picture", "lizard", "combat", "quest" };

        private static void CheckTextTable()
        {
            Check.Group("Text table (UWText.T/F, UWTextEnglish, language files - cleanup step 8.5)");

            try
            {
                CheckTextTableIds();
                CheckTextTableSettings();
                CheckTextTableCode();
                CheckTextPseudo();
                CheckTextLanguageFile();
            }
            finally
            {
                UWText.UseEnglish();
            }
        }

        private static void CheckTextTableIds()
        {
            IReadOnlyList<string> ids = UWText.TextIds;
            StringBuilder problems = new StringBuilder();

            foreach (string textId in ids)
            {
                if (!s_textId.IsMatch(textId))
                    problems.Append("malformed id ").Append(textId).Append("; ");
                else if (!s_textAreas.Contains(textId.Substring(0, textId.IndexOf('.'))))
                    problems.Append("id of no area ").Append(textId).Append("; ");

                if (string.IsNullOrEmpty(UWText.English(textId)))
                    problems.Append("empty text ").Append(textId).Append("; ");
            }

            Check.Str("table: ids given twice", string.Join(",", UWText.TextIdsGivenTwice), string.Empty);
            Check.Str("table: every id well formed, in an area, with a text", problems.ToString(), string.Empty);

            string areas = string.Join(", ", ids.GroupBy(id => id.Substring(0, id.IndexOf('.')))
                .Select(group => group.Key + " " + group.Count()));

            Check.Pass("table: ids", ids.Count + " (" + areas + ")");
        }

        /// <summary>Every id a setting row names (UWUserSettingsTable) is in the table.</summary>
        private static void CheckTextTableSettings()
        {
            StringBuilder missing = new StringBuilder();
            int idCount = 0;

            foreach (UWSettingDef def in UWUserSettingsTable.All)
            {
                List<string> ids = new List<string> { def.LabelId, def.HintId };

                if (def.ChoiceIds != null)
                    ids.AddRange(def.ChoiceIds);

                foreach (string id in ids)
                {
                    if (id == null)
                        continue;

                    idCount++;

                    if (!UWText.HasText(id))
                        missing.Append(id).Append("; ");
                }
            }

            Check.Str("settings: every row's id has a text (" + idCount + " ids)", missing.ToString(), string.Empty);
            Check.Str("settings: a label reads through the table", UWUserSettingsTable.MusicVolume.Label, "Music volume");
            Check.Str("settings: choices read through the table", string.Join(",", UWUserSettingsTable.SmoothRampTicks.ChoiceLabels),
                "0.6 s,0.3 s,0.15 s,At once");
        }

        // ------------------------------------------------- The code

        private static void CheckTextTableCode()
        {
            string root = CheckContext.ProjectRoot;

            if (root == null)
            {
                Check.Pass("code: ids in the code", "skipped - no source tree");

                return;
            }

            HashSet<string> used = new HashSet<string>();
            StringBuilder missing = new StringBuilder();
            StringBuilder arguments = new StringBuilder();
            StringBuilder plainWithPlaceholders = new StringBuilder();
            int calls = 0;
            int files = 0;

            foreach (string file in Directory.GetFiles(Path.Combine(root, "Assets"), "*.cs", SearchOption.AllDirectories))
            {
                if (Path.GetFileName(file).StartsWith("UWTextEnglish", StringComparison.Ordinal))
                    continue;

                // The generated rule table: its keys ("combat.damage.minimumBase") are rules.json's, not text ids.
                if (Path.GetFileName(file) == "UWRulesTable.cs")
                    continue;

                string source = File.ReadAllText(file);
                string name = Path.GetFileName(file);

                if (source.IndexOf("UWText", StringComparison.Ordinal) < 0 && source.IndexOf('"') < 0)
                    continue;

                files++;

                // Every literal that looks like an id of an area: in a call, an array, a field - not in a comment, and not a row's own
                // id (Id = "layout.window", the setting rows).
                string code = Regex.Replace(source, "//[^\\n]*", string.Empty);

                foreach (Match match in Regex.Matches(code, "(\\bId\\s*=\\s*)?\"([a-z]+\\.[A-Za-z0-9_.\\-]*[A-Za-z0-9_])\""))
                {
                    if (match.Groups[1].Success)
                        continue;

                    string id = match.Groups[2].Value;

                    if (!s_textAreas.Contains(id.Substring(0, id.IndexOf('.'))))
                        continue;

                    used.Add(id);

                    if (!UWText.HasText(id))
                        missing.Append(name).Append(": ").Append(id).Append("; ");
                }

                foreach (Match match in Regex.Matches(source, "UWText\\.(T|F)\\(\\s*\"([^\"]+)\""))
                {
                    calls++;

                    string id = match.Groups[2].Value;
                    string english = UWText.English(id);

                    if (english == null)
                        continue;

                    int wanted = UWText.PlaceholderCount(english);

                    if (match.Groups[1].Value == "T")
                    {
                        if (wanted > 0)
                            plainWithPlaceholders.Append(name).Append(": ").Append(id).Append("; ");

                        continue;
                    }

                    int given = CountCallArguments(source, match.Index + match.Value.IndexOf('(')) - 1;

                    if (given != wanted)
                        arguments.Append(name).Append(": ").Append(id).Append(" given ").Append(given)
                            .Append(", wants ").Append(wanted).Append("; ");
                }

                // UWGameTexts.Sentence(id, ...): a message line's frame, the
                // data before the id.
                foreach (Match match in Regex.Matches(source, "UWText\\.Sentence\\(\\s*[^,\"()]+(\\(\\))?\\s*,\\s*\"([^\"]+)\""))
                {
                    calls++;

                    string id = match.Groups[2].Value;
                    string english = UWText.English(id);

                    if (english == null)
                        continue;

                    int given = CountCallArguments(source, match.Index + match.Value.IndexOf('(')) - 2;

                    if (given != UWText.PlaceholderCount(english))
                        arguments.Append(name).Append(": ").Append(id).Append(" given ").Append(given)
                            .Append(", wants ").Append(UWText.PlaceholderCount(english)).Append("; ");
                }
            }

            // The setting rows' ids are built from the keys (UWUserSettingsTable.Rows), not written out.
            foreach (UWSettingDef def in UWUserSettingsTable.All)
            {
                used.Add(def.LabelId ?? string.Empty);
                used.Add(def.HintId ?? string.Empty);

                if (def.ChoiceIds != null)
                    used.UnionWith(def.ChoiceIds);
            }

            string unused = string.Join(", ", UWText.TextIds.Where(id => !used.Contains(id)));

            Check.Str("code: every id named in " + files + " files exists", missing.ToString(), string.Empty);
            Check.Str("code: every F call (of " + calls + " T and F calls) fills its placeholders", arguments.ToString(), string.Empty);
            Check.Str("code: no T call names a text with placeholders", plainWithPlaceholders.ToString(), string.Empty);
            Check.Str("code: every id of the table is named", unused, string.Empty);
        }

        /// <summary>The arguments of a call whose "(" stands at the index: top-level commas plus one.
        /// Strings, characters and nested brackets are skipped.</summary>
        private static int CountCallArguments(string source, int open)
        {
            int depth = 0;
            int commas = 0;

            for (int at = open; at < source.Length; at++)
            {
                char ch = source[at];

                if (ch == '"' || ch == '\'')
                {
                    bool verbatim = ch == '"' && at > 0 && source[at - 1] == '@';

                    for (at++; at < source.Length && source[at] != ch; at++)
                    {
                        if (source[at] == '\\' && !verbatim)
                            at++;
                    }

                    continue;
                }

                if (ch == '(' || ch == '[' || ch == '{')
                    depth++;
                else if (ch == ')' || ch == ']' || ch == '}')
                {
                    depth--;

                    if (depth == 0)
                        return commas + 1;
                }
                else if (ch == ',' && depth == 1)
                    commas++;
            }

            return -1;
        }

        // ------------------------------------------------- Languages

        private static void CheckTextPseudo()
        {
            UWText.UsePseudo();

            StringBuilder problems = new StringBuilder();
            int shortCount = 0;

            foreach (string id in UWText.TextIds)
            {
                string english = UWText.English(id);
                string pseudo = UWText.T(id);

                if (pseudo == english || !pseudo.StartsWith("[") || !pseudo.EndsWith("]"))
                    problems.Append("unchanged ").Append(id).Append("; ");

                if (UWText.PlaceholderSet(pseudo) != UWText.PlaceholderSet(english))
                    problems.Append("placeholders ").Append(id).Append("; ");

                if (Regex.Matches(pseudo, "<").Count != Regex.Matches(english, "<").Count)
                    problems.Append("tags ").Append(id).Append("; ");

                if (Visible(pseudo).Length < Visible(english).Length * 2.8)
                    shortCount++;

                object[] args = Enumerable.Range(0, UWText.PlaceholderCount(english)).Select(at => (object)at).ToArray();

                if (UWText.F(id, args) == pseudo && args.Length > 0)
                    problems.Append("F does not fill ").Append(id).Append("; ");
            }

            Check.Str("pseudo: every text changed, placeholders and tags kept, F fills", problems.ToString(), string.Empty);
            Check.Int("pseudo: texts shorter than 2.8 times the English", shortCount, 0);
            Check.Str("pseudo: a short one", UWText.T("setup.done"), "[DDoooonneeee~~]");
            Check.Str("pseudo: placeholders untouched", UWText.F("keys.slot", 3), "[AAAAccttiiiioooonn bbaaaarr sslloooott 3~~~~~~~~~]");
            Check.Str("pseudo: a setting row's choices follow", UWUserSettingsTable.SmoothRampTicks.ChoiceLabels[3], "[AAAAtt oooonncceeee~~~]");
            Check.Str("pseudo: the language's name", UWText.LanguageName, UWText.PseudoLanguage);

            UWText.UseEnglish();

            Check.Str("english: back", UWText.T("setup.done") + "|" + UWUserSettingsTable.SmoothRampTicks.ChoiceLabels[3], "Done|At once");
        }

        /// <summary>A text without its placeholders, rich text tags and line breaks: what a reader sees of it (the pseudo
        /// generator copies line breaks as markup, so a text of many short lines counted them against itself).</summary>
        private static string Visible(string text)
        {
            return Regex.Replace(text, @"\{\d[^}]*\}|</?(b|i|color|size)(=[^>]*)?>|[\r\n\t]", string.Empty);
        }

        /// <summary>A language file: the pseudo texts for every other id, written out and read back,
        /// with a comment, an empty line, a line without a TAB, an unknown id, a text with other
        /// placeholders than the English and an id given twice.</summary>
        private static void CheckTextLanguageFile()
        {
            List<string> ids = UWText.TextIds.Where((id, at) => at % 2 == 0 && id != "keys.slot").ToList();
            string translated = UWTextLanguageFile.Write(ids, id => UWText.Pseudo(UWText.English(id)));
            string fileText = "\uFEFF# a test language\r\n\r\n" + translated.Replace("\n", "\r\n")
                + "no tab on this line\n"
                + "no.such.id\tx\n"
                + "keys.slot\tSlot without its number\n"
                + "setup.done\tFertig\n"
                + "setup.game.title\tLine one\\nLine two\\tTabbed \\\\ back\n";

            UWTextLanguageFile file = UWTextLanguageFile.Parse(fileText);

            Check.Int("file: texts read", file.Texts.Count, ids.Count + (ids.Contains("setup.game.title") ? 0 : 1)
                + (ids.Contains("setup.done") ? 0 : 1));
            Check.Int("file: the bad lines reported", file.Problems.Count, 3 + (ids.Contains("setup.done") ? 1 : 0)
                + (ids.Contains("setup.game.title") ? 1 : 0));

            UWText.UseLanguage("test", file);

            string first = ids.First(id => id != "setup.done" && id != "setup.game.title");
            string other = UWText.TextIds.First(id => !ids.Contains(id) && id != "keys.slot");

            Check.Str("file: a translated id", UWText.T(first), UWText.Pseudo(UWText.English(first)));
            Check.Str("file: an id the file lacks stays English", UWText.T(other), UWText.English(other));
            Check.Str("file: a text with other placeholders stays English", UWText.F("keys.slot", 4), "Action bar slot 4");
            Check.Str("file: the later of two lines counts", UWText.T("setup.done"), "Fertig");
            Check.Str("file: escapes", UWText.T("setup.game.title"), "Line one\nLine two\tTabbed \\ back");
            Check.Str("file: an unknown id gives itself", UWText.T("no.such.id"), "no.such.id");
            Check.Str("file: the name", UWText.LanguageName, "test");
            Check.Str("file: written and read again", UWTextLanguageFile.Unescape(UWTextLanguageFile.Escape("a\\b\nc\td")), "a\\b\nc\td");

            UWText.UseEnglish();

            Check.Str("english: every id back", string.Join(",", UWText.TextIds.Where(id => UWText.T(id) != UWText.English(id))), string.Empty);
        }
    }
}
