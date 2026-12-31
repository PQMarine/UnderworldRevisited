using System.IO;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE TEMPLATE OF THE PORT'S OWN TEXTS (UWTextTemplate): what the editor menu and `uwdump text-template` write. The
    /// English template reads back as the English with no line skipped; a shipped translation brought up to date comes
    /// back byte for byte (it is in the table's order and complete); a made-up translation of a few lines - one out of
    /// order, one with a comment above it, one whose id is gone, one the game skips - keeps its lines as written, adds the
    /// missing ids as comments with their English, and lists and keeps the obsolete one. Data-free; the shipped file only
    /// with a source tree.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckTextTemplate()
        {
            Check.Group("Text template (UWTextTemplate - uwdump text-template, translation wave 6)");

            string english = UWTextTemplate.English();
            UWTextLanguageFile back = UWTextLanguageFile.Parse(english);
            int differing = 0;

            foreach (string id in UWText.TextIds)
            {
                if (!back.Texts.TryGetValue(id, out string text) || text != UWText.English(id))
                    differing++;
            }

            ExpectBool("template: starts with the header line", english.StartsWith(UWTextTemplate.Header, System.StringComparison.Ordinal), true);
            Check.Str("template: every line reads", string.Join("; ", back.Problems), string.Empty);
            ExpectInt("template: every id with its English (" + UWText.TextIds.Count + ")", back.Texts.Count - differing, UWText.TextIds.Count);

            // The template updated from itself is itself.
            UWTextTemplate.Result self = UWTextTemplate.Update(english);

            ExpectBool("update: the English template comes back unchanged", self.Text == english && self.Added.Count == 0
                && self.Obsolete.Count == 0 && self.Problems.Count == 0, true);

            // A made-up translation (every word invented).
            string first = UWText.TextIds[0];
            string second = UWText.TextIds[1];
            string last = UWText.TextIds[UWText.TextIds.Count - 1];
            string madeUp = "# xq, a made-up language\n\n"
                + second + "\tZweto\\nmurk\n"
                + "# the first one, moved\n" + first + "\tAinsto\n"
                + "gone.away.id\tFurro\n"
                + "grammar.look.you_see\tVu zei {7}.\n"
                + "# the end\n";
            UWTextTemplate.Result update = UWTextTemplate.Update(madeUp);
            string[] lines = update.Text.Split('\n');

            ExpectInt("update: lines kept", update.Kept, 3);
            ExpectInt("update: ids added as comments", update.Added.Count, UWText.TextIds.Count - 3);
            Check.Str("update: the obsolete id", string.Join(",", update.Obsolete), "gone.away.id");
            Check.Str("update: the top first, then the moved line with its comment, then the second as written",
                lines[0] + "|" + lines[1] + "|" + lines[2] + "|" + lines[3] + "|" + lines[4],
                "# xq, a made-up language||# the first one, moved|" + first + "\tAinsto|" + second + "\tZweto\\nmurk");
            ExpectBool("update: a missing id as a comment with its English", update.Text.IndexOf("\n# " + last + "\t"
                + UWTextLanguageFile.Escape(UWText.English(last)) + "\n", System.StringComparison.Ordinal) >= 0, true);
            ExpectBool("update: the obsolete line kept at the end, then the closing comment",
                update.Text.EndsWith("# obsolete: gone.away.id\tFurro\n# the end\n", System.StringComparison.Ordinal), true);
            ExpectBool("update: a line the game skips is kept as written and named",
                update.Text.IndexOf("\ngrammar.look.you_see\tVu zei {7}.\n", System.StringComparison.Ordinal) >= 0
                && update.Problems.Count == 1 && update.Problems[0].IndexOf("grammar.look.you_see", System.StringComparison.Ordinal) >= 0, true);

            UWTextLanguageFile updated = UWTextLanguageFile.Parse(update.Text);

            ExpectBool("update: the result reads - the kept texts, the rest English", updated.Texts.Count == 2
                && updated.Texts[first] == "Ainsto" && updated.Texts[second] == "Zweto\nmurk", true);

            // The shipped translations come back byte for byte.
            string root = CheckContext.ProjectRoot;
            string folder = root == null ? null : Path.Combine(root, "Languages");

            if (folder == null || !Directory.Exists(folder))
            {
                Check.Pass("update: the shipped translations", "skipped - no source tree");

                return;
            }

            foreach (string file in Directory.GetFiles(folder, "*.tsv"))
            {
                if (file.EndsWith(UWGameTextPack.FileSuffix, System.StringComparison.OrdinalIgnoreCase))
                    continue;

                string content = File.ReadAllText(file, Encoding.UTF8).TrimStart('﻿').Replace("\r\n", "\n");
                UWTextTemplate.Result shipped = UWTextTemplate.Update(content);

                ExpectBool(Path.GetFileName(file) + ": brought up to date, the same bytes (" + shipped.Kept + " kept)",
                    shipped.Text == content && shipped.Added.Count == 0 && shipped.Obsolete.Count == 0, true);
            }
        }
    }
}
