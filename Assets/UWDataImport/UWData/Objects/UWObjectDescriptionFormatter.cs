#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// Original raw descriptions (string block 4, see UWGameData.GetObjectDescription)
    /// encode article and singular/plural directly in the string instead of as a finished
    /// sentence:
    /// - "&amp;" separates singular (left) from plural (right), e.g. "a_torch&amp;torches".
    /// - "_" separates article (left) from the item name (right) and becomes a
    ///   space, e.g. "a_hand axe" -> "a hand axe".
    ///
    /// There are still exceptions to this scheme that are deliberately not
    /// handled until a concrete case turns up.
    ///
    /// THE ENGLISH NAME FORMAT only: the names go through the
    /// language's grammar (IUWGrammar; UWGameTexts.ObjectName), whose English rules call these; the "You
    /// see" frame is the grammar's, IUWGrammar.LookSentence.
    /// </summary>
    public static class UWObjectDescriptionFormatter
    {
        /// <summary>The resolution of "&amp;" and "_" - the name with its article.</summary>
        public static string FormatItemName(string? rawDescription, bool plural = false)
        {
            if (string.IsNullOrEmpty(rawDescription))
                return string.Empty;

            return ApplyArticle(ChosenForm(rawDescription, plural));
        }

        /// <summary>
        /// fix_name_string's choice (UnderworldExhumed ui/GAMESTRN.C, both games): the singular before the "&amp;" or the
        /// plural after it - and a plural of a name without "&amp;" is the whole string with an "s" (the second game's original
        /// says "You see 10 arrows."; "an_arrow" has no plural form).
        /// </summary>
        private static string ChosenForm(string raw, bool plural)
        {
            int ampersandIndex = raw.IndexOf('&');

            if (ampersandIndex >= 0)
                return plural ? raw.Substring(ampersandIndex + 1) : raw.Substring(0, ampersandIndex);

            return plural ? raw + "s" : raw;
        }

        /// <summary>
        /// Resolves the "_" and determines the article ANEW, based on the word that follows.
        ///
        /// The article is in the string, but it only works as long as nothing comes
        /// in between. As soon as a condition word is inserted, it no longer fits: with
        /// "sturdy" in front, "an_open door" becomes "an sturdy open door", the original writes
        /// "a sturdy open door". The reference does the same, see
        /// look.GetArticle: it picks the article for the quality word if there is one, otherwise
        /// for the name.
        ///
        /// Only "a" and "an" are touched. If something else is there, such as "the", it stays.
        /// </summary>
        private static string ApplyArticle(string text)
        {
            int separator = text.IndexOf('_');

            if (separator < 0)
                return text;

            string article = text.Substring(0, separator);
            string rest = text.Substring(separator + 1);

            if (!string.Equals(article, "a", System.StringComparison.OrdinalIgnoreCase)
                && !string.Equals(article, "an", System.StringComparison.OrdinalIgnoreCase))
                return article + " " + rest;

            return (StartsWithVowel(rest) ? "an " : "a ") + rest;
        }

        /// <summary>Does the text start with a vowel? The reference checks exactly these five
        /// letters too, without special cases.</summary>
        public static bool StartsWithVowel(string text)
        {
            if (string.IsNullOrEmpty(text))
                return false;

            switch (char.ToUpperInvariant(text[0]))
            {
                case 'A':
                case 'E':
                case 'I':
                case 'O':
                case 'U':
                    return true;

                default:
                    return false;
            }
        }

        /// <summary>Only the bare item name WITHOUT article - the part after the "_",
        /// e.g. "a_pole" -&gt; "pole". For messages that bring their own article,
        /// such as "The pole cannot be used on that." (see UWItemDrag). Descriptions without
        /// "_" (e.g. "leather leggings") stay unchanged.</summary>
        public static string FormatBareItemName(string? rawDescription, bool plural = false)
        {
            string name = FormatItemName(rawDescription, plural);

            // THE ARTICLE OF THE FORM CHOSEN: a plural after the "&amp;" has no article. "loaves of bread" must not be cut at its
            // first blank, because the singular before it has a "_".
            int spaceIndex = string.IsNullOrEmpty(rawDescription) ? -1 : ChosenForm(rawDescription, plural).IndexOf('_');

            if (spaceIndex < 0)
                return name;

            int cut = name.IndexOf(' ');
            return cut < 0 ? name : name.Substring(cut + 1);
        }
    }
}
