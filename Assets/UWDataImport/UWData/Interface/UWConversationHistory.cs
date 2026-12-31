#nullable enable

using System;
using System.Collections.Generic;
using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE MODERN CONVERSATION'S HISTORY AS RICH TEXT IN PARTS, engine-free (UWModernConversation supplies the colours,
    /// a head's room and the heads, and measures the parts): each speaker in its colour, the player's answers indented,
    /// a little room between the entries, the original's page marks gone (UWConversationLayout.WithoutPageBreaks) and
    /// what rich text would read as a tag escaped (UWRichText.Escape). Built when lines came, the size or the look
    /// changed, not every frame.
    ///
    /// THE PARTS: a text's mesh holds under 65000 vertices and the outline makes 30 of a letter, so one text ends at
    /// 2166 letters. Past them VertexHelper.FillMesh throws at every rebuild and the last mesh stays: nothing new would
    /// show, and the scroll could not reach it (Vernix by his longest way has 2449 letters). So a new part begins between
    /// two entries before PartLetters are passed. An entry has 395 at most, which the pseudo language makes about 1100.
    ///
    /// A CHANGE OF SPEAKER (the second game's switch_pic) has no text: the new speaker's head instead, on a line of its
    /// height (the head's room the caller gives, by the face), counted as HeadLetters, its text following on the same
    /// part. A mark says in which part and after which text the head stands.
    /// </summary>
    public static class UWConversationHistory
    {
        /// <summary>A new part begins before this many letters would be passed.</summary>
        public const int PartLetters = 1500;

        /// <summary>The letters counted for a head: its text follows on the same part.</summary>
        public const int HeadLetters = 500;

        /// <summary>Where a head stands: its part and the part's text before it (line ends at its end trimmed).</summary>
        public struct Mark<THead>
        {
            public int Part;

            public string TextBefore;

            public THead Head;
        }

        /// <summary>The room between two entries at this text size: a line of a third of the size.</summary>
        public static string Gap(int fontSize)
        {
            return "\n<size=" + Math.Max(2, fontSize / 3) + "> </size>\n";
        }

        /// <summary>The letters of a text that count for a part's size: all but white space.</summary>
        public static int Letters(string text)
        {
            int letters = 0;

            foreach (char letter in text)
            {
                if (!char.IsWhiteSpace(letter))
                    letters++;
            }

            return letters;
        }

        /// <summary>
        /// The first lineCount of the lines as parts of rich text. headOf gives a picture's head (null: none, the change
        /// of speaker is left out), headRoom the unseen line a head stands on, hexOf a line's colour ("#RRGGBB");
        /// marks gets the heads' places, cleared first.
        /// </summary>
        public static List<string> Parts<THead>(IReadOnlyList<UWConversationSession.Line> lines, int lineCount, int fontSize,
            Func<int, THead> headOf, string headRoom, Func<UWConversationSession.Line, string> hexOf, List<Mark<THead>> marks)
            where THead : class
        {
            List<string> parts = new List<string>();
            StringBuilder text = new StringBuilder();
            string gap = Gap(fontSize);
            bool underHead = false;
            int letters = 0;

            marks.Clear();

            for (int lineIndex = 0; lineIndex < lineCount && lineIndex < lines.Count; lineIndex++)
            {
                UWConversationSession.Line line = lines[lineIndex];

                if (line.Picture != 0)
                {
                    THead head = headOf(line.Picture);

                    if (head != null)
                    {
                        NextEntry(parts, text, ref letters, HeadLetters, gap);
                        marks.Add(new Mark<THead> { Part = parts.Count, TextBefore = text.ToString().TrimEnd('\n'), Head = head });
                        // An unseen letter, not a space: a last line of spaces does not count for the text's height,
                        // and the newest head stood below the view until its text came.
                        text.Append(headRoom);
                        underHead = true;
                    }

                    continue;
                }

                if (line.Text == null)
                    continue;

                string lineText = UWRichText.Escape(UWConversationLayout.WithoutPageBreaks(line.Text));

                if (lineText.Length == 0)
                    continue;

                int entry = Letters(lineText);

                if (underHead)
                    text.Append('\n');
                else
                    NextEntry(parts, text, ref letters, entry, gap);

                letters += entry;
                underHead = false;

                string hex = hexOf(line);

                if (line.IsPlayer)
                    lineText = "    " + lineText.Replace("\n", "\n    ");

                text.Append("<color=").Append(hex).Append('>').Append(lineText).Append("</color>");
            }

            parts.Add(text.ToString());

            return parts;
        }

        /// <summary>Before an entry: the gap to the last one, or a new part where it would pass PartLetters.</summary>
        private static void NextEntry(List<string> parts, StringBuilder text, ref int letters, int entry, string gap)
        {
            if (text.Length == 0)
                return;

            if (letters + entry <= PartLetters)
            {
                text.Append(gap);

                return;
            }

            parts.Add(text.ToString());
            text.Clear();
            letters = 0;
        }
    }
}
