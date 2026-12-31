#nullable enable

using System;
using System.Collections.Generic;
using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE TEMPLATE OF THE PORT'S OWN TEXTS: the whole English table
    /// as a language file (id, TAB, text - the format at UWText), the file a translator starts from, and
    /// the same file brought up to date for a translation made against an older release. One code for
    /// the editor's menu (Underworld Revisited / Text / Write the English texts, UWLanguageMenu) and
    /// `uwdump text-template`, so both write the same bytes.
    ///
    /// UPDATING (Update): a translation's lines are kept as they stand - the text exactly as written,
    /// escapes and all, never read and written back - in the table's order; the comment and empty lines
    /// above a line stay above it, those before the first line stay at the top, those after the last at
    /// the end. An id the translation lacks is added as a COMMENT holding its English ("# id TAB
    /// English", NewPrefix): the game keeps the English until the translator removes the "# " and
    /// translates - an empty text would show nothing, an empty text being a text. A line whose id the
    /// table no longer knows is OBSOLETE: listed, and kept at the end as a comment ("# obsolete: id TAB
    /// text"), so the text of a renamed id is not lost. A line the game would skip (other placeholders
    /// than the English, a select that does not read) is kept as it is and listed. A translation in the
    /// table's order with every id comes back byte for byte (line ends as "\n").
    /// </summary>
    public static class UWTextTemplate
    {
        /// <summary>The first line of a template.</summary>
        public const string Header = "# Underworld Revisited's own texts: id TAB text (\\n a line break)\n";

        /// <summary>What a missing id's comment line starts with.</summary>
        public const string NewPrefix = "# ";

        /// <summary>What an obsolete line's comment starts with.</summary>
        public const string ObsoletePrefix = "# obsolete: ";

        /// <summary>The English table as a language file: the header line, then every id with its English
        /// in the table's order.</summary>
        public static string English()
        {
            return Header + UWTextLanguageFile.Write(UWText.TextIds, UWText.English);
        }

        /// <summary>What Update did.</summary>
        public sealed class Result
        {
            /// <summary>The updated file.</summary>
            public string Text = string.Empty;

            /// <summary>Lines of the translation kept.</summary>
            public int Kept;

            /// <summary>Ids added as comments with their English.</summary>
            public readonly List<string> Added = new List<string>();

            /// <summary>Ids the table no longer knows (kept at the end as comments).</summary>
            public readonly List<string> Obsolete = new List<string>();

            /// <summary>Lines kept although the game skips them, ids given twice (the later line kept, as
            /// the game counts it), and lines without an id that were dropped.</summary>
            public readonly List<string> Problems = new List<string>();
        }

        /// <summary>One line of a translation, raw: its id, the text exactly as written, and the comment
        /// and empty lines that stood above it.</summary>
        private sealed class Line
        {
            public string Id = string.Empty;

            public string RawText = string.Empty;

            public readonly List<string> Above = new List<string>();
        }

        /// <summary>A translation brought up to date with the table (see the class): existing is the
        /// content of the translator's &lt;code&gt;.tsv. A byte order mark goes, line ends become "\n";
        /// everything else of a kept line is as it was.</summary>
        public static Result Update(string existing)
        {
            Result result = new Result();
            Dictionary<string, Line> lines = new Dictionary<string, Line>(StringComparer.Ordinal);
            List<Line> order = new List<Line>();
            List<string>? top = null;
            List<string> pending = new List<string>();
            string content = existing.TrimStart('﻿').Replace("\r\n", "\n");

            if (content.EndsWith("\n", StringComparison.Ordinal))
                content = content.Substring(0, content.Length - 1);

            string[] rows = content.Length == 0 ? new string[0] : content.Split('\n');

            for (int rowIndex = 0; rowIndex < rows.Length; rowIndex++)
            {
                string row = rows[rowIndex].TrimEnd('\r');

                // Comments and empty lines go with the line below them.
                if (row.Length == 0 || row[0] == '#')
                {
                    pending.Add(row);

                    continue;
                }

                int tab = row.IndexOf('\t');

                if (tab <= 0)
                {
                    result.Problems.Add("line " + (rowIndex + 1) + ": no id and TAB - dropped");

                    continue;
                }

                // Before the first line: the file's top.
                if (top == null)
                {
                    top = new List<string>(pending);
                    pending.Clear();
                }

                Line line = new Line { Id = row.Substring(0, tab).Trim(), RawText = row.Substring(tab + 1) };

                line.Above.AddRange(pending);
                pending.Clear();

                if (lines.TryGetValue(line.Id, out Line earlier))
                {
                    result.Problems.Add("line " + (rowIndex + 1) + ": " + line.Id + " again, the later text kept");
                    order.Remove(earlier);
                    line.Above.InsertRange(0, earlier.Above);
                }

                lines[line.Id] = line;
                order.Add(line);
            }

            if (top == null)
            {
                top = new List<string>(pending);
                pending.Clear();
            }

            // What the game would make of the lines: the ones it skips are named, and kept all the same.
            foreach (string problem in UWTextLanguageFile.Parse(existing).Problems)
            {
                if (problem.IndexOf(": unknown id ", StringComparison.Ordinal) < 0 && problem.IndexOf(" again, ", StringComparison.Ordinal) < 0
                    && problem.IndexOf(": no id and TAB", StringComparison.Ordinal) < 0)
                    result.Problems.Add(problem + " - kept as it is; the game shows the English");
            }

            StringBuilder text = new StringBuilder();

            Append(text, top);

            foreach (string id in UWText.TextIds)
            {
                if (lines.TryGetValue(id, out Line line))
                {
                    Append(text, line.Above);
                    text.Append(line.Id).Append('\t').Append(line.RawText).Append('\n');
                    result.Kept++;

                    continue;
                }

                text.Append(NewPrefix).Append(id).Append('\t').Append(UWTextLanguageFile.Escape(UWText.English(id) ?? string.Empty)).Append('\n');
                result.Added.Add(id);
            }

            foreach (Line line in order)
            {
                if (UWText.HasText(line.Id))
                    continue;

                Append(text, line.Above);
                text.Append(ObsoletePrefix).Append(line.Id).Append('\t').Append(line.RawText).Append('\n');
                result.Obsolete.Add(line.Id);
            }

            Append(text, pending);
            result.Text = text.ToString();

            return result;
        }

        private static void Append(StringBuilder text, List<string> lines)
        {
            foreach (string line in lines)
                text.Append(line).Append('\n');
        }
    }
}
