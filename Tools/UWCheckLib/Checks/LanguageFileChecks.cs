using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Every language file of the port's own texts the repository
    /// ships (Languages/&lt;code&gt;.tsv beside the game; the game-text packs, &lt;code&gt;.strings.tsv, are
    /// never in the repository and are skipped). Each file reads without a skipped line - every id
    /// known, the same {n} placeholders as the English, no id twice - and holds every id of the
    /// table; its texts keep the blanks the English has at its ends (the message lines join pieces
    /// around them, and an editor that strips trailing blanks would glue words together), and use
    /// only the characters the classic fonts draw: printable ASCII and the letters
    /// UWFontGlyphBuilder adds. Also: every select and plural reads with the
    /// language's own CLDR categories (no warning either), the generic grammar's header reads
    /// (UWGrammarGeneric.CheckHeader), and the frames that leave an argument to their game pieces are
    /// the ones expected for the file (s_leftOut: its pack's pieces must name it). Data-free; skipped
    /// without a source tree.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckLanguageFiles()
        {
            Check.Group("Language files of Underworld Revisited's own texts (Languages/*.tsv)");

            string root = CheckContext.ProjectRoot;

            if (root == null)
            {
                Check.Pass("language files", "skipped - no source tree");

                return;
            }

            string folder = Path.Combine(root, "Languages");
            List<string> files = Directory.Exists(folder)
                ? Directory.GetFiles(folder, "*.tsv")
                    .Where(file => !file.EndsWith(UWGameTextPack.FileSuffix, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(file => file, StringComparer.Ordinal).ToList()
                : new List<string>();

            Check.Str("languages: game-text packs kept out of the repository's Languages folder",
                Directory.Exists(folder)
                    ? string.Join(", ", Directory.GetFiles(folder, "*" + UWGameTextPack.FileSuffix).Select(Path.GetFileName))
                    : string.Empty, string.Empty);

            if (files.Count == 0)
            {
                Check.Pass("languages: files", "none");

                return;
            }

            foreach (string filePath in files)
            {
                string name = Path.GetFileName(filePath);
                UWTextLanguageFile languageFile = UWTextLanguageFile.Parse(File.ReadAllText(filePath, Encoding.UTF8));
                List<string> missing = UWText.TextIds.Where(id => !languageFile.Texts.ContainsKey(id)).ToList();
                StringBuilder ends = new StringBuilder();
                StringBuilder characters = new StringBuilder();

                // A language with a font of its own (grammar.rule.font) draws the rest
                // with it.
                bool ownFont = languageFile.Texts.TryGetValue(UWLanguageFont.FontRuleId, out string fontRule)
                    && UWLanguageFont.Parse(fontRule, null).Count > 0;

                foreach (KeyValuePair<string, string> pair in languageFile.Texts)
                {
                    string english = UWText.English(pair.Key) ?? string.Empty;

                    if (TrailingBlanks(pair.Value) != TrailingBlanks(english))
                        ends.Append(pair.Key).Append("; ");

                    foreach (char ch in pair.Value)
                    {
                        if ((ch < ' ' && ch != '\n') || (ch > '~' && !ownFont && Array.IndexOf(UWFontGlyphBuilder.Characters, ch) < 0))
                        {
                            characters.Append(pair.Key).Append(" U+").Append(((int)ch).ToString("X4")).Append("; ");

                            break;
                        }
                    }
                }

                Check.Str(name + ": every line read (known id, the English placeholders, once)", string.Join("; ", languageFile.Problems), string.Empty);
                Check.Str(name + ": every id of the table there (" + languageFile.Texts.Count + " of " + UWText.TextIds.Count + ", "
                    + missing.Count + " missing)", string.Join(", ", missing.Take(20)), string.Empty);
                Check.Str(name + ": the trailing blanks of the English kept", ends.ToString(), string.Empty);
                Check.Str(name + (ownFont ? ": no control codes (its own font draws the rest)" : ": only characters the classic fonts draw"),
                    characters.ToString(), string.Empty);

                // Select and plural read with the language's own categories, the
                // generic grammar's header reads, and which frames leave an argument to their game pieces.
                string code = Path.GetFileNameWithoutExtension(filePath);
                string pluralCode = languageFile.Texts.TryGetValue("grammar.rule.plural", out string rule) && rule.Trim() != UWText.AutoRule ? rule.Trim() : code;
                StringBuilder format = new StringBuilder();
                List<string> left = new List<string>();

                foreach (string textId in UWText.TextIds)
                {
                    if (!languageFile.Texts.TryGetValue(textId, out string text))
                        continue;

                    foreach (UWMessageFormat.Problem problem in UWMessageFormat.Check(text, -1, pluralCode))
                        format.Append(textId).Append(": ").Append(problem).Append("; ");

                    string leftOut = UWTextLanguageFile.LeftOut(textId, text);

                    if (leftOut.Length > 0)
                        left.Add(textId + " {" + leftOut + "}");
                }

                Check.Str(name + ": select and plural read, with " + pluralCode + "'s categories", format.ToString(), string.Empty);
                Check.Str(name + ": the generic grammar's header reads", string.Join("; ",
                    UWGrammarGeneric.CheckHeader(id => languageFile.Texts.TryGetValue(id, out string value) ? value : null)), string.Empty);

                if (s_leftOut.TryGetValue(name, out string wanted))
                    Check.Str(name + ": the frames that leave an argument to their game pieces", string.Join(", ", left), wanted);
                else
                    Check.Pass(name + ": the frames that leave an argument to their game pieces", left.Count == 0 ? "none" : string.Join(", ", left));
            }
        }

        /// <summary>The frames each shipped language file leaves an argument of to its game pieces
        /// (UWTextFragments): its pack's pieces must name it, so a change here is on purpose.</summary>
        private static readonly Dictionary<string, string> s_leftOut = new Dictionary<string, string>
        {
            { "de.tsv", "msg.repair.result {1}, msg.shrine.advanced_greatly {1}, msg.shrine.advanced {1}" }
        };

        private static int TrailingBlanks(string text)
        {
            return text.Length - text.TrimEnd(' ').Length;
        }
    }
}
