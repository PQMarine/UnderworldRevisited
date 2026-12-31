#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// The conversation function "contains" as UW.EXE has it (Contains_ovr093_ED4).
    ///
    ///   - the SECOND argument (the typed text, [bx-2]) is searched for the FIRST (the keyword,
    ///     [bx-4]); both are lowercased first (seg039_3495_85A: class 4 of the character table,
    ///     A-Z, plus 0x20; in the original a string with an @ variable is a copy and keeps its case,
    ///     ours lowercases it as well);
    ///   - a hit counts only as a WHOLE WORD: the character before it is the start of the text, a
    ///     blank (class 1: space, tab to carriage return) or a punctuation mark (class 0x40), and
    ///     the one after it the end of the text, a blank or a punctuation mark - digits and letters
    ///     are no boundary (the table at dseg 1E01);
    ///   - after a hit that is no whole word the search goes on behind it, a keyword's length
    ///     further.
    /// </summary>
    public static class UWConversationTextRules
    {
        public static bool ContainsWord(string text, string keyword)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(keyword))
                return false;

            string lowerText = Lower(text);
            string lowerKeyword = Lower(keyword);
            int from = 0;

            while (from <= lowerText.Length)
            {
                int at = lowerText.IndexOf(lowerKeyword, from, System.StringComparison.Ordinal);

                if (at < 0)
                    return false;

                int end = at + lowerKeyword.Length;

                if ((at == 0 || IsBoundary(lowerText[at - 1]))
                    && (end >= lowerText.Length || IsBoundary(lowerText[end])))
                    return true;

                from = end;
            }

            return false;
        }

        /// <summary>
        /// compare(a, b): the same text, ignoring case (the reference). Folded as contains folds, so a typed
        /// "GRÜN" is the conversation's "grün" in either function, on every runtime.
        /// </summary>
        public static bool SameText(string left, string right)
        {
            return string.Equals(Lower(left), Lower(right), System.StringComparison.Ordinal);
        }

        /// <summary>A-Z, as the table marks them, plus the Latin-1 capitals of a translation (the German umlauts:
        /// A-umlaut 0xC4 to 0xE4), 0xC0 to 0xDE without the sign for times; the English data has none.
        /// Everything else stays (the sharp s has no capital).</summary>
        private static string Lower(string text)
        {
            char[] chars = text.ToCharArray();

            for (int at = 0; at < chars.Length; at++)
            {
                char letter = chars[at];

                if ((letter >= 'A' && letter <= 'Z') || (letter >= 'À' && letter <= 'Þ' && letter != '×'))
                    chars[at] = (char)(letter + 0x20);
            }

            return new string(chars);
        }

        /// <summary>Class 1 (blanks) or 0x40 (punctuation) of the table at dseg 1E01; beyond ASCII (a
        /// translation's text) every character that is neither letter nor digit - the German quotation
        /// marks, the dashes - as the punctuation it is.</summary>
        private static bool IsBoundary(char letter)
        {
            if (letter == ' ' || (letter >= '\t' && letter <= '\r'))
                return true;

            if (letter >= '\u0080')
                return !char.IsLetterOrDigit(letter);

            return (letter >= '!' && letter <= '/') || (letter >= ':' && letter <= '@')
                || (letter >= '[' && letter <= '`') || (letter >= '{' && letter <= '~');
        }
    }
}
