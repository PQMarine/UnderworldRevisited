#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Text layout in the original fonts without any rendering: character and line spacing,
    /// cleaning up original strings and wrapping them at word boundaries. Engine-free;
    /// UWFontRenderer on the Unity side renders the
    /// wrapped lines into textures.
    /// </summary>
    public static class UWTextLayout
    {
        /// <summary>
        /// Spacing between two characters in pixels.
        ///
        /// Zero, not one. The characters carry no gap of their own, and the font is
        /// italic - the slant already separates them. An extra pixel makes the text
        /// wider than in the original, so clearly that the 9674 of a save game reads as 9874: with the
        /// original spacing the 7 places its left column exactly into the gap that distinguishes a 6 from an 8.
        /// </summary>
        public const int CharacterSpacing = 0;

        /// <summary>
        /// Additional spacing between two lines.
        ///
        /// Zero, for the same reason as the character spacing: the characters already bring
        /// their spacing with them. font5x6p is six pixels high, descenders as in g and y sit in the
        /// last of them.
        ///
        /// The check: the message box is 30 pixels high and the scroll holds five
        /// messages - five times six gives exactly those 30.
        /// </summary>
        public const int LineSpacing = 0;

        /// <summary>
        /// Cleans up an original string for display.
        ///
        /// The texts use typewriter quotation marks (`` and '') and contain
        /// two special characters whose exact meaning is not documented: '_' appears
        /// where the sentence has a space ("attacked_._._."), and '^' at the start of
        /// embedded quotations. Here they are treated as a space and as nothing respectively - an
        /// observation, not an evidenced rule.
        /// </summary>
        public static string CleanText(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            return text
                .Replace("``", "\"")
                .Replace("''", "\"")
                .Replace("^", string.Empty)
                .Replace("_", " ")
                .TrimEnd('\r', '\n');
        }

        /// <summary>Wraps text at word boundaries to a maximum width - and, in a text with Chinese or
        /// Japanese characters, between them too (WrapTextBetweenCharacters).</summary>
        public static List<string> WrapText(UWFont font, string text, int maxWidth)
        {
            List<string> lines = new List<string>();

            if (!font.IsLoaded || string.IsNullOrEmpty(text))
                return lines;

            if (HasBreakAnywhere(text))
                return WrapTextBetweenCharacters(font, text, maxWidth);

            string[] words = text.Split(' ');
            string current = string.Empty;

            // Leading spaces belong to the line. The first word of a still empty line is taken over without a separator, so
            // with a leading space that first word is empty and the space must not vanish. Four
            // pixels of difference are enough to wrap a line one word too late (in the original the Lakshi letter wraps
            // after "your").
            bool firstWord = true;

            foreach (string word in words)
            {
                string candidate = firstWord ? word : current + " " + word;

                firstWord = false;

                if (font.MeasureText(candidate, 0, CharacterSpacing) > maxWidth && current.Length > 0)
                {
                    lines.Add(current);
                    current = word;
                }
                else
                {
                    current = candidate;
                }
            }

            if (current.Length > 0)
                lines.Add(current);

            return lines;
        }

        // ------------------------------------------------- Chinese and Japanese

        /// <summary>
        /// A character a line may break before or after without a blank: the CJK ideographs, kana and
        /// their signs and punctuation, the full-width forms (U+2E80 to U+9FFF, U+F900 to U+FAFF, U+FF00 to
        /// U+FFEF). Chinese and Japanese write no blanks between words; Korean does, and its syllables
        /// (U+AC00 ...) wrap at the blanks as English does.
        /// </summary>
        public static bool IsBreakAnywhere(char letter)
        {
            return (letter >= '⺀' && letter <= '鿿') || (letter >= '豈' && letter <= '﫿')
                || (letter >= '＀' && letter <= '￯');
        }

        /// <summary>Signs a line must not start with (closing marks, the comma and full stop, the long
        /// vowel mark) and signs it must not end with (opening marks) - the simplest rules of the two
        /// languages' line breaking.</summary>
        private const string NoBreakBefore = "、。，．！？：；」』）】〕〉》ー・…";

        private const string NoBreakAfter = "「『（【〔〈《";

        private static bool HasBreakAnywhere(string text)
        {
            foreach (char letter in text)
            {
                if (IsBreakAnywhere(letter))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// WrapText for a text with Chinese or Japanese characters: the same greedy rule as WrapText - a
        /// piece goes onto the line while the line stays within the width, else it starts the next one -
        /// with the pieces being the words between blanks and, inside them, every character next to a
        /// CJK one (IsBreakAnywhere), never before a closing or after an opening mark. A blank between two
        /// lines goes, as in WrapText; a break between characters loses nothing.
        /// </summary>
        public static List<string> WrapTextBetweenCharacters(UWFont font, string text, int maxWidth)
        {
            List<string> lines = new List<string>();

            if (!font.IsLoaded || string.IsNullOrEmpty(text))
                return lines;

            string current = string.Empty;
            bool first = true;

            foreach (string word in text.Split(' '))
            {
                // The word's pieces; an empty word (a blank at the start, two blanks) is one empty piece,
                // as in WrapText.
                int start = 0;

                for (int at = 1; at <= Math.Max(1, word.Length); at++)
                {
                    bool canBreak = at >= word.Length
                        || ((IsBreakAnywhere(word[at - 1]) || IsBreakAnywhere(word[at]))
                            && NoBreakBefore.IndexOf(word[at]) < 0 && NoBreakAfter.IndexOf(word[at - 1]) < 0);

                    if (!canBreak)
                        continue;

                    string piece = word.Substring(start, Math.Min(at, word.Length) - start);
                    string candidate = first ? piece : current + (start == 0 ? " " : string.Empty) + piece;

                    first = false;

                    if (font.MeasureText(candidate, 0, CharacterSpacing) > maxWidth && current.Length > 0)
                    {
                        lines.Add(current);
                        current = piece;
                    }
                    else
                    {
                        current = candidate;
                    }

                    start = at;
                }
            }

            if (current.Length > 0)
                lines.Add(current);

            return lines;
        }
    }
}
