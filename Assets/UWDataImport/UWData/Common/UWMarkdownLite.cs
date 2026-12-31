#nullable enable

using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace UWDataImport.UWData
{
    /// <summary>
    /// A MOD'S README.md IN THE MODS WINDOW: the little of Markdown a readme uses, turned into
    /// the rich text Unity's interface text knows (b, i, color) - nothing more is drawn:
    ///
    ///   # Heading           bold in the accent colour (every level alike)
    ///   **bold** *italic*   b and i (underscores are left alone: names_with_underscores are common in mods)
    ///   - item, 1. item     a bullet or the number, indented by the list's depth
    ///   > quote             indented, in italics
    ///   [text](address)     the text and the address in brackets; an image's alt text alone - ON PURPOSE NEVER A
    ///                       LINK TO CLICK: the game parses no address out of a mod to show a
    ///                       button for it or to open it, so a mod never leads from the game to the system's
    ///                       handlers (Windows opens any registered scheme, not only web pages)
    ///   `code`, ```code```  as written, without the marks
    ///   ---                 an empty line
    ///
    /// The lines of a paragraph are joined with a space, as Markdown joins them (a readme wrapped at 80 columns
    /// reads as one paragraph in a narrow window); two spaces at a line's end keep its break. A tag of Unity's rich
    /// text written in the readme itself is broken up, so it shows as written.
    /// </summary>
    public static class UWMarkdownLite
    {
        private static readonly Regex s_heading = new Regex(@"^\s{0,3}(#{1,6})\s+(.*?)\s*#*\s*$");

        private static readonly Regex s_bullet = new Regex(@"^(\s*)[-*+]\s+(.*)$");

        private static readonly Regex s_numbered = new Regex(@"^(\s*)(\d+)[.)]\s+(.*)$");

        private static readonly Regex s_quote = new Regex(@"^\s{0,3}>\s?(.*)$");

        private static readonly Regex s_rule = new Regex(@"^\s{0,3}([-*_])(\s*\1){2,}\s*$");

        private static readonly Regex s_fence = new Regex(@"^\s{0,3}(```|~~~)");

        private static readonly Regex s_image = new Regex(@"!\[([^\]]*)\]\([^)]*\)");

        private static readonly Regex s_link = new Regex(@"\[([^\]]+)\]\(([^)\s]+)(\s+""[^""]*"")?\)");

        private static readonly Regex s_bold = new Regex(@"\*\*(?=\S)(.+?)(?<=\S)\*\*");

        private static readonly Regex s_italic = new Regex(@"(?<![*\w])\*(?=[^\s*])(.+?)(?<=[^\s*])\*(?![*\w])");

        private static readonly Regex s_code = new Regex(@"`([^`]+)`");

        private static readonly Regex s_unityTag = new Regex(@"<(/?)(b|i|size|color|material|quad)\b", RegexOptions.IgnoreCase);

        /// <summary>The readme as rich text; accentHex the headings' colour ("RRGGBB").</summary>
        public static string ToRichText(string markdown, string accentHex)
        {
            if (string.IsNullOrEmpty(markdown))
                return markdown;

            string[] lines = markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            List<string> outputLines = new List<string>();
            StringBuilder paragraph = new StringBuilder();
            bool code = false;

            void Flush()
            {
                if (paragraph.Length > 0)
                {
                    outputLines.Add(paragraph.ToString());
                    paragraph.Clear();
                }
            }

            foreach (string raw in lines)
            {
                if (s_fence.IsMatch(raw))
                {
                    Flush();
                    code = !code;
                    continue;
                }

                if (code)
                {
                    outputLines.Add("    " + Escape(raw));
                    continue;
                }

                if (raw.Trim().Length == 0)
                {
                    Flush();

                    if (outputLines.Count > 0 && outputLines[outputLines.Count - 1].Length > 0)
                        outputLines.Add(string.Empty);

                    continue;
                }

                Match match;

                if ((match = s_heading.Match(raw)).Success)
                {
                    Flush();
                    outputLines.Add("<b><color=#" + accentHex + ">" + Inline(match.Groups[2].Value) + "</color></b>");
                    continue;
                }

                if (s_rule.IsMatch(raw))
                {
                    Flush();
                    outputLines.Add(string.Empty);
                    continue;
                }

                if ((match = s_bullet.Match(raw)).Success)
                {
                    Flush();
                    outputLines.Add(Indent(match.Groups[1].Value) + "• " + Inline(match.Groups[2].Value));
                    continue;
                }

                if ((match = s_numbered.Match(raw)).Success)
                {
                    Flush();
                    outputLines.Add(Indent(match.Groups[1].Value) + match.Groups[2].Value + ". " + Inline(match.Groups[3].Value));
                    continue;
                }

                if ((match = s_quote.Match(raw)).Success)
                {
                    Flush();
                    outputLines.Add("    <i>" + Inline(match.Groups[1].Value) + "</i>");
                    continue;
                }

                // A paragraph's line: joined to the one before, unless that one ended with two spaces.
                bool hardBreak = raw.EndsWith("  ");
                string line = Inline(raw.Trim());

                if (paragraph.Length > 0)
                    paragraph.Append(' ');

                paragraph.Append(line);

                if (hardBreak)
                    Flush();
            }

            Flush();

            while (outputLines.Count > 0 && outputLines[outputLines.Count - 1].Length == 0)
                outputLines.RemoveAt(outputLines.Count - 1);

            return string.Join("\n", outputLines);
        }

        /// <summary>A list item's indent: four spaces for every two of the source's.</summary>
        private static string Indent(string leading)
        {
            return new string(' ', (leading.Replace("\t", "  ").Length / 2) * 4);
        }

        private static string Inline(string text)
        {
            string converted = Escape(text);

            converted = s_code.Replace(converted, "$1");
            converted = s_image.Replace(converted, "$1");
            converted = s_link.Replace(converted, match => match.Groups[1].Value == match.Groups[2].Value
                ? match.Groups[1].Value : match.Groups[1].Value + " (" + match.Groups[2].Value + ")");
            converted = s_bold.Replace(converted, "<b>$1</b>");
            converted = s_italic.Replace(converted, "<i>$1</i>");

            return converted.Replace("\\*", "*").Replace("\\#", "#").Replace("\\`", "`");
        }

        /// <summary>A tag of Unity's rich text in the readme itself broken up ("< b"), so it shows as written.</summary>
        private static string Escape(string text)
        {
            return s_unityTag.Replace(text, "< $1$2");
        }
    }
}
